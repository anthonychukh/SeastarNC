# SeastarNC — Product Spec

> Living spec reconstructed from source code, README, and demos as of commit `be0d3f0`. Reflects current intent + a few generalizations (per scope decision: target Rhino 8, generalize hardware, keep CV/MIDI/Firefly).

---

## 1. One-line description

**SeastarNC is a Grasshopper plug-in that turns Rhino geometry into G-code and streams it over USB to a Marlin/Repetier-class controller in real time, with first-class support for non-cartesian kinematics including 6-axis 3-rotational-axis hybrids.**

## 2. Why it exists

Off-the-shelf slicers (Cura, PrusaSlicer, Simplify3D) assume:
- 3 linear axes + 1 extruder.
- Sliced infill of a closed solid.
- One-shot file generation; the host plugs it into OctoPrint.

SeastarNC exists because the project's prototype is a delta printer with **three additional rotational input axes** (a Spherical Parallel Manipulator end-effector + Anycubic Linear Plus carriage). For that machine:
- The path is authored as a curve in Rhino with a per-vertex orientation plane, not derived from a solid.
- The rotation has to be inverse-kinematically resolved into 3 input angles per waypoint.
- The user wants to **steer the head live** — pose curves, sensor input, MIDI, OpenCV — and have the result appear on the machine within milliseconds.

The plug-in is therefore a **path-authoring CAM environment + a streaming controller** in one. Not a slicer.

## 3. Target users

- **Researchers and architectural-fabrication labs** running custom 6-axis robotic arms, hybrid extruder/mill heads, or non-planar additive workflows.
- **Computational designers** who already live in Grasshopper and want machine control as nodes, not as an external file handoff.
- **Educational settings** demonstrating CNC kinematics, slicing math, or real-time control loops.

Out of scope: end-users who want a one-click slicer for a generic FDM printer — they should use PrusaSlicer.

## 4. Top-level user journey

1. Define the machine: bed shape, build volume, drive system (cartesian / delta), tool list (extruder / mill bit), optional rotational-axes assembly (SPM or generic spherical Euler-angle stack).
2. (Optionally) ingest a Slic3r `.ini` configuration as a `Config` object so feedrates, layer heights, filament density etc. drive automatic extrusion-rate calculation.
3. Author the path: feed Rhino curves (planar or spatial), per-vertex orientation planes, feedrates, and tool indices into the Path components. Use Path operators (`Join`, `Insert`, `Translate`, `Action`, `Servo`, `PinState`, `MCommand`) to compose.
4. Preview: 3D path visualization with color-mapped feed/extrusion-width display in Rhino's viewport.
5. Export: convert the Path object to G-code lines (`PathGcode` component) and either save to file (`FileSaver`) or stream live.
6. Stream live:
   - `Connect` opens a serial port to the controller and runs the initiation sequence (line-number reset, firmware probe, temperature probe, position probe).
   - `Add2Queue` appends lines to the outgoing buffer.
   - `ReadWrite` is a self-expiring component that pulls from the queue and writes to the port as soon as the printer's internal buffer has room, parsing `ok N`, `resend`, `busy` from the inbound stream.
7. Jog manually (planned, see §5.9): pop open the `SimForm` jog panel — a chromeless WinForms window with directional buttons (`-X`, `+X`, …) and a freehand entry textbox — and emit jog G-code (`G91` / `G1 Xn Fn` / `G90`) directly through `Add2Queue.AddToQueue(...)`. Lets the operator nudge the machine, home an axis, or send ad-hoc M-codes without leaving Rhino.

## 5. Component catalog (current)

Components live under the "Seastar" tab in Grasshopper. There are ~45 components grouped into eight categories. Component GUIDs are stable — any future refactor MUST preserve them so existing `.gh` files keep loading.

### 5.1 Config (`01 | Config`) — 7 components
Read & write Slic3r-style INI bundles, extract setting groups (print / filament / printer / router), and synthesize a `Config` object holding both raw settings and a `Machine` reference.

| Component | Purpose |
|---|---|
| `ConfigINI` | Open a Slic3r `.ini` bundle, expose Print / Filament / Printer setting lists. |
| `ConfigPrint`, `ConfigFilament`, `ConfigPrinter`, `ConfigRouter` | Surface one settings group as keyed text and auto-spawn input sliders for known keys. |
| `ConfigGetSetting` | Look up an individual key. |
| `ConfigSaveINI` | Write a synthesized configuration back to disk. |

### 5.2 Machine (`02 | Machine`) — 7 components
Construct the `Machine` object (build volume, tool list, kinematic preset) and the rotational-axes assembly.

| Component | Purpose |
|---|---|
| `MachineCreate` | Build a `Machine` from intervals (rectangular or circular bed), tool list, optional rotational axes, and optional delta calibration constants (`Ae`, `Ar`, `Aco`, `L`). |
| `ToolCreateExtruder` | Extruder tool: nozzle diameter, X/Y/Z offset. |
| `ToolCreateMill` | Mill bit: diameter, shape (flat / ball / custom), feed, spindle speed, plunge/retract rate. |
| `AxesCreateSPM` | Spherical Parallel Manipulator: chassis radius, link half-angles `α1`, `α2`, `γ`, `β`, mount and effector offsets. |
| `AxesCreateSpherical` | Generic 3-axis Euler stack with selectable order (`XYZ`, `ZXZ`, `ZYX`, …) packed as a byte flag. |
| `ZXZPlane`, `XYZPlane` | Forward/inverse helpers exposing the math under the two supported rotation orders. |

### 5.3 Path (`03 | Path`) — 12 components
Compose, manipulate, and inspect `Path` objects (lists of `Block` waypoints).

| Component | Purpose |
|---|---|
| `PathPolyline` | Generic polyline → Path (3-axis or with per-vertex orientation planes). |
| `PathPolylinePrint` | Same, for printing — supports auto-extrusion-rate from Config (layer height × extrusion width × multiplier). |
| `PathTranslate` | Translate/transform path. |
| `PathJoin` | Join paths whose endpoints meet within tolerance, optionally flipping to align direction. |
| `PathInsert` | Insert a path or a command Block at a specific index. |
| `PathDecompose` | Inspect: extract coordinates, orientations, feedrates, E rates, M commands, comments. |
| `PathAction` | Attach action / event blocks to waypoints. |
| `PathPinState` | Toggle controller digital pins inline. |
| `PathServo` | Drive an RC servo channel. |
| `MCommand` | Insert arbitrary `M<n> P<n> S<n>` blocks. |
| `PathER` | Set or override extrusion rate per block. |
| `PathGcode` | Compile a `Path` into G-code lines, applying rotational-axes IK and machine-volume bounds-checking. |

### 5.4 File (`04 | File`) — 2 components
| Component | Purpose |
|---|---|
| `FileSaver` | Write G-code (or arbitrary text) to disk; supports overwrite-or-increment. |
| `FileDate` | Stamp filenames with current date/time. |

### 5.5 Connect (`05 | Connect`) — 3 components
Real-time serial control. Singleton: only one `Connect` per Grasshopper canvas.

| Component | Purpose |
|---|---|
| `Connect` | Open/close the serial port. Sets line-number, polls firmware (`M115`), temperature (`M105`), position (`M114`), and runs the user's init G-code if enabled. |
| `Add2Queue` | Push G-code lines onto the outbound queue. |
| `ReadWrite` | Self-expiring pump: reads inbound `ok N` / `resend` / `busy` messages, packs outbound lines respecting a desired in-flight window (default `queueSize = 5`), adds line numbers + XOR checksums. |

### 5.6 Sim (`06 | Sim`) — 2 components
| Component | Purpose |
|---|---|
| `PathPreview` | Custom Rhino-viewport preview of the path: color-mapped feed rate or extrusion width, optional text annotations, optional SPM linkage arcs. |
| `PathSim` | Step-through simulation with viewport controls (a custom GH_ComponentAttributes-based UI). |

### 5.7 CV (`07 | CV`) — 10 components
OpenCvSharp4-based image processing intended for closed-loop control (live correction from a webcam looking at the print).

| Component | Purpose |
|---|---|
| `Camera2` | Webcam capture (uses a background thread; results exposed as OpenCv `Mat`). |
| `ColorSpace`, `ColorTrans` | Color-space conversions. |
| `EdgeDetect`, `Blur`, `Morphology` | Standard CV filter chain. |
| `MSER`, `Face` | Feature detection. |
| `DecomposeCamera` | Get intrinsics from an OpenCv `Mat`. |
| `ToFireFly` | Bridge to the Firefly plugin's `Firefly_Bitmap` so the existing Firefly viewport components can render the result. |

### 5.8 MIDI (`Midi`) — 2 components
| Component | Purpose |
|---|---|
| `ReadMIDI` | Read a `.mid` file and expose notes per channel as time/note/duration. Used to drive percussive printer movements (see `Demo_DrawItDoIt.gh`). |
| `DeltaJogCarriage` | Jog a delta printer carriage; used in MIDI-driven motion demos. |

### 5.9 Manual jog UI (planned, under "05 | Connect") — `SimForm`

A standalone WinForms control panel — chromeless, draggable via `WndProc` hit-test override, drop-shadowed by `Dropshadow` (`DropShadow.cs`), with rounded corners via `RoundedRectangles.RoundedRectangle` (`RoundedRectangle.cs`) and a custom `RoundButton` Button subclass.

**Intended behavior** (not yet wired):
- Directional buttons (`-X`, `+X`, and by extension `±Y`, `±Z`, `±A/B/C` for rotational axes) emit jog G-code on click — `G91 \n G1 X-<step> F<feed> \n G90` style — into the outbound queue via `SerialComponentLibrary.Add2Queue.AddToQueue(string, ref List<string>)` (public static, callable from any UI).
- A textbox accepts freeform G/M commands the user types (e.g., `M104 S200`, `G28 Z`) and submits them to the same queue on Enter.
- The round centre button is reserved for home / quick-stop (TBD).
- Step size and feed rate are configurable per-button (TBD where the state lives — the Form, the `Connect` component, or a separate jog-config component).

**Current state:** the chrome, layout, and drag/drop-shadow plumbing exist; `SimForm.cs:145` `Button1_Click` is empty, no buttons wire to `Add2Queue`, and the Form is never opened from any component. Spawning will eventually live behind a context-menu item on the `Connect` component (`Open Jog Panel`) or as a separate `JogPanel` component.

**Integration constraints:**
- Must check `Connect.thisPort.IsOpen` and `Connect.printerReady` before submitting; `Add2Queue.AddToQueue` already gates on `thisPort.IsOpen` but a disabled-button UI is friendlier than a silent drop.
- Belongs in the same `SerialComponentLibrary` namespace as `Add2Queue` so the static call doesn't need extra `using`s.
- The Form should be modeless and singleton-per-canvas; opening a second one while one is live shouldn't stack a second jog source.
- Existing `DeltaJogCarriage` MIDI component should share jog-emit code with `SimForm` once both are integrated — same G-code shape (`G91`/`G1`/`G90`), same `Add2Queue` hook.

## 6. Domain model

```
Tool ──────┐
           ▼
Machine    Build volume   ─┐
 ├── Tools[]               │
 ├── bed shape & dims      │
 ├── drive system          ├──► Config ──► Path ──► Gcode (lines)
 ├── delta calibration     │      ▲                    │
 │                         │      │                    ▼
 └── RotationAxes (one of) │   raw settings        serial stream
       ├── SPM             │   from Slic3r INI         │
       │   α1, α2, γ, β, r │                           ▼
       │   homePlane,      │                       physical printer
       │   targetPlane     │
       │                   │
       └── SphericalAxes   │
           system byte     │
           Euler XYZ/ZXZ   │

Block: a single G-code line worth of state
  coordinate: Point3d?      (X,Y,Z)
  orientation: Plane?       (resolved to A,B,C via IK at gcode time)
  arc: Arc?                 (G2/G3)
  F: feed rate              (mm/min)
  ER: extrusion rate        (mm²/min — area/time, lossy but matches Slic3r mental model)
  SS: spindle speed         (rpm)
  G: motion mode            (0 / 1 / 2 / 3 / 28 / 92 / …)
  T: tool index
  M[], P[], S[]: parallel arrays of M-commands + their params
  comment

Path = ordered List<Block> + startCoori/endCoori bookmarks
                        + reference Config
```

### Key invariants
- `Path.startCoori` / `endCoori` point at the first/last Block whose `coordinate.HasValue` — so command-only Blocks at the head or tail aren't treated as path endpoints. `Join`, `Insert`, `Flip` all maintain this.
- `Block.M`, `Block.P`, `Block.S` are parallel lists of the same length. `AddM` is the only safe mutator.
- A negative value in `Block.M[i]` actually emits `G<|n|>` — encoded so a single list can carry mixed `G`/`M` codes. Easy to miss.
- `SPM.UpdateConfig(target, true)` mutates `axesU/V/W`, `angleA/B/C`, and (via `UpdateHomeMountPlane`) `homePlane` and `mountPlane`. **Not thread-safe.** Re-entered from `PathPreview`, `Gcode.UpdateLines`, and `PathSim` — the current design relies on the Grasshopper solver serializing these.
- `Connect` uses **static fields** (`thisPort`, `N`, `lastNsent`, `ok`, `resend`, `busy`, `queue`, `logQueue`) so other components on the canvas can read/mutate them. This is why `AddedToDocument` rejects a second `Connect`. The singleton is intentional.

## 7. Streaming serial protocol

Line format on the wire:
```
N<lineNum> <command> *<xorChecksum>
```
The XOR checksum is computed over `N<n> <command>` (excluding the `*` and what follows) — see `Gcode.AddCheckSum`.

Handshake:
1. `Connect` opens the port (default `250000` baud, XON/XOFF, RTS+DTR enabled).
2. Sends `M110` to reset line number → `M115` firmware probe → `M105` temp → `M114` position → `M111 S7` debug.
3. If the operator enables it, the init G-code is added to the queue (`M105`, `M114`, `T0`, `M20`, `M80`, `M220 S100`, `M221 S100`, `M111 S6`, `M155 S1`, `G28`).
4. Inbound parser (`DataReceivedHandler`) updates `firmwareInfo`, `ok` (last acked line number), `resend`, `busy`.

Flow control:
- `ReadWrite` re-expires itself at the end of every `SolveInstance`, creating a busy-loop. It dequeues as many lines as `(ok + queueSize) - lastNsent` allows, packs them into one chunk, writes once. Default `queueSize = 5`, configurable via the static `Connect.queueSize`.
- Resend handling exists but is commented out in `ReadWrite.SolveInstance` (around line 374). Real-world resend recovery is therefore incomplete.

## 8. Kinematics

### 8.1 Delta forward kinematics
`Machine.DeltaForwardKinematics(double[] dZ)` reconstructs the effector position from the three carriage Z heights using trilateration (en.wikipedia.org/wiki/True_range_multilateration). Column angles default to 210°/330°/90°. Diagonal-rod length `L`, delta radius `Ar`, end-effector horizontal offset `Ae`, carriage horizontal offset `Aco` are configured per-machine.

### 8.2 SPM inverse kinematics
The SPM math follows Shaoping Bai, *Optimum design of spherical parallel manipulators for a prescribed workspace* (Aalborg). Per leg `i ∈ {0,1,2}`:
- Compute leg orientation `v` from target plane and `β`.
- Compute `u` from `γ`.
- Solve the input angle by reducing to a quadratic in `t = tan(θ/2)`:

```
a = vy·(sγ·cα1 − cγ·sα1) − vz·(cγ·cα1 + sγ·sα1) − cα2
b = vx·sα1
c = vy·(sγ·cα1 + cγ·sα1) − vz·(cγ·cα1 − sγ·sα1) − cα2
t = (−2b − √(4b² − 4ac)) / 2a
θ = 2·atan(t)
```

The negative root is taken unconditionally → returns NaN outside the workspace, which `TestInputAngle` uses to clip. `WorkSpace(res, intervalMax)` brute-forces a grid over the target Euler range to visualize the reachable set.

### 8.3 Spherical (Euler) axes
`SphericalAxes` supports XYZ (byte=72) and ZXZ (byte=8) decompositions explicitly. Other orders are encoded in the byte but `GetPlaneRotation` only handles XYZ and ZXZ today (returns NaN otherwise).

## 9. G-code dialect

- Marlin/Repetier-compatible.
- Position: `G90`/`G91`; extrusion: `M82`/`M83`. Selected from `Gcode` constructor flags.
- Coordinate output is decimal-padded by `Block.ToGCode(psc)` to a fixed precision (`F<psc>`).
- 4–6 axes: when `Machine.rAxes.type != None` and the Block has an `orientation`, `Gcode.UpdateLines` emits `A`, `B`, `C` after the IK pass (in degrees).
- Unit awareness: `Rhino.RhinoDoc.ActiveDoc.ModelUnitSystem` is read and a scale factor (mm → m × 1000, etc.) is applied so a Rhino file in meters still produces millimeter G-code.
- Bounds check: `Machine.Volume.IsPointInside(...)` skips Blocks outside the build volume, logging the index in the warning.

Companion firmware: github.com/anthonychukh/Repetier6X (a 6-axis Repetier fork).

## 10. Non-goals

- No mesh slicing. Path authoring is curve-based; the user is responsible for producing the curves (manually, via Grasshopper, or via Firefly sensor input).
- No multi-host coordination. Single Grasshopper canvas, single serial port, single machine.
- No GCode dialect translation. Marlin/Repetier only; no LinuxCNC/Fanuc dialect support and no plan to add it.
- No cloud, no telemetry, no auth. Local serial only.
- No commercial support; CC/MIT-licensed research code.

## 11. Generalization plan (per "Generalize + keep SPM preset")

The codebase today couples four concepts that should be teased apart:

1. **Machine kinematics** (delta / cartesian forward + inverse) — already an abstraction.
2. **Rotational-axes mechanism** (SPM, generic Euler stack, future: hexapod, gimbal) — abstracted via `RotationAxes` + enum, but each new type currently demands a `switch` in `Gcode.UpdateLines`.
3. **Wire protocol / firmware quirks** (line-number reset cadence, checksum, init sequence, resend semantics) — hard-coded to one Marlin-like firmware today.
4. **Machine configuration source** (build volume, drive system, EEPROM-backed settings) — currently assumed to come from a Slic3r `.ini` bundle, conflated with print settings. The rest of the industry has split these.

For Rhino 8 modernization:
- Promote each rotational mechanism to an `IRotationAxes` interface with `UpdateConfig(Plane target)` → `(double a, double b, double c)` and `WorkspaceTest(Plane target) → bool`. Ship `SpmRotationAxes` as the built-in preset.
- Promote firmware-specific behavior to an `IFirmwareProtocol` so a future "Klipper" or "RepRapFirmware" variant doesn't require touching `Connect`.
- Promote config ingestion to an `IMachineConfigSource` so importers can be plural (see §11.1).
- Keep current SPM presets so the SPACE10 prototype keeps working.

Not blocking modernization, but worth recording so we don't bake the prototype's hardware further into the codebase during the refactor.

### 11.1 Machine-config ingestion — beyond Slic3r `.ini`

The current `ConfigINI` component reads a Slic3r-format bundle and uses it for both *machine* (build volume, drive system) and *print* (layer height, feedrate, extrusion width) settings. In 2026 these have diverged across the ecosystem, and for SeastarNC's non-FDM use cases (milling, custom 6-axis) the print half is mostly irrelevant.

**Format landscape:**

| Ecosystem | Format | Online database |
|---|---|---|
| PrusaSlicer / SuperSlicer | `.ini` bundles (Slic3r heritage) | [`prusa3d/PrusaSlicer-settings`](https://github.com/prusa3d/PrusaSlicer-settings) (official) + [`PrusaSlicer-settings-non-prusa-fff`](https://help.prusa3d.com/article/profiles-for-3rd-party-printers_246178) (community, ~80 vendors, MIT). |
| OrcaSlicer / Bambu Studio | JSON (`machine_model` + `machine` profile types) | [`OrcaSlicer/resources/profiles`](https://github.com/OrcaSlicer/OrcaSlicer/wiki/How-to-create-profiles). Converter scripts exist [PrusaSlicer → Orca](https://github.com/theophile/SuperSlicer_to_Orca_scripts). |
| Cura | `.curaprofile` (zipped XML), `.def.json` for machines | Bundled in app; no canonical community repo. |
| Klipper firmware | `printer.cfg` (INI-like) | [`Klipper3d/klipper/config`](https://github.com/Klipper3d/klipper/tree/master/config) — vetted "printer-/kit-/generic-" prefixed configs. |
| Marlin firmware | Compiled + EEPROM, queryable at runtime | [`MarlinFirmware/Configurations`](https://github.com/MarlinFirmware/Configurations) for compile-time defaults; [`M115`](https://marlinfw.org/docs/gcode/M115.html) + `M503` at runtime. |

**Plan:** make `IMachineConfigSource` plural. Keep `.ini` parsing, but reframe it as one importer among several:

| Source | Component | Purpose |
|---|---|---|
| Slic3r `.ini` bundle | `ConfigINI` (existing) | Print settings (layer height, feedrate, extrusion, filament). Retarget away from machine config. |
| Live `M115` + `M503` query | `ConfigFromPrinter` (new) | The printer self-describes its build volume, axis count, capabilities, EEPROM-backed steps/mm and accel. **SeastarNC already sends `M115` in the init handshake (`Component_Control.cs:147`) and stores the response in `firmwareInfo` but never parses it — biggest missed opportunity in the current code.** |
| Klipper `printer.cfg` | `ConfigKlipperCfg` (new, optional) | If Klipper support is on the roadmap, parses kinematic type, steps/mm, max accel from a community-vetted file. |
| OrcaSlicer JSON | `ConfigOrcaJson` (new, optional) | Cleaner schema than `.ini`; growing ecosystem; matches Bambu. |

Strictly additive: existing `.gh` files using `ConfigINI` keep working. New components let SeastarNC catch up with how Cura/OctoPrint/Moonraker discover machines today, and unlock the existing public databases (~80 PrusaSlicer vendor INIs are usable as-is).

## 12. Known issues & gaps surfaced during this review

- `Component_Control.cs` line 242: `inData.Remove(0, 3)` to strip "ok " is fragile — fails if firmware echoes `ok\n` without trailing space, or if `ok` appears mid-line. A trim-and-regex parse would be more robust.
- `Block.ToGCode` has a dead branch for orientation (commented out body). `Gcode.UpdateLines` is the path actually used for export.
- `Path.Bridge`, `Path.TravelBridge`, `Path.ToString` are stubs returning empty lists.
- `Resend` handling in `ReadWrite.SolveInstance` is commented out.
- `Config` parses INI keys but writes them back with `=` only — comments, `[section]` headers from the source bundle are not preserved.
- The static `Connect.thisPort` is never disposed on canvas close — only on `RemovedFromDocument` of the `Connect` component. If the user closes Grasshopper with the port open, it leaks.
- `Gcode.UpdateLines` (line 3146) compares the wrong axis when checking the `Z` move-under-tolerance — `Abs(lastZ - …)` is computed in the X/Y branches above but the close-enough check on the trailing `else` references the X/Y test result. Likely intentional (any axis within tol counts), but the code reads as a bug. Worth confirming.
- **`SimForm` manual jog UI is unwired.** `Button1_Click` (line 145) is empty; no button calls `Add2Queue.AddToQueue`; the Form is never opened from any component. The chrome (drag, drop-shadow, rounded corners, `RoundButton` subclass) is built but the behavior is a stub. See §5.9 for the intended design.

## 13. Document lineage

- README.md (project), Beaver.cs (main data model), `Component_*` files (Grasshopper-facing).
- SPACE10 residency research, summer 2019.
- Anycubic Linear Plus + custom 3-axis SPM end-effector prototype.
- Companion firmware: Repetier6X.
