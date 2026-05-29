# CLAUDE.md — SeastarNC project notes

> Notes for future Claude sessions working in this repo. Read this **after** SPEC.md when starting fresh. SPEC.md = what the product does. This file = how the code is laid out, what to watch out for, and where the landmines are.

## What this repo is

A Grasshopper plug-in (`.gha`) for Rhino written in C# that does path planning + real-time serial control of 3D printers/CNCs, with a focus on 6-axis hybrids. Repository name: **SeastarNC** (renamed from **Beaver**; many files and namespaces still say "Beaver" — do not rename in code without a tested rebuild, the `Beaver` and `Seastar` names are load-bearing for serialized component IDs).

See **SPEC.md** for the product spec and **MODERNIZATION.md** for the Rhino 6 → Rhino 8 migration plan.

## Repo layout

```
SeastarNC#/                 ← repo root (the trailing `#` denotes C#; ignore it)
├── Beaver/                 ← the only project. Output goes to bin/ as Seastar.gha
│   ├── Beaver.cs           ← 3,884 lines: ALL data-model classes
│   │                         (Tool, SPM, SphericalAxes, RotationAxes,
│   │                          Machine, Config, Command, Block, Path, Gcode,
│   │                          MidiExtension, Extension, Resources)
│   ├── BeaverInfo.cs       ← GH_AssemblyInfo entry point. Renames the plugin to "Seastar".
│   ├── Component_Config.cs ← 7 GH_Components, "01 | Config" subcategory
│   ├── Component_Machine.cs← 7 GH_Components, "02 | Machine" subcategory
│   ├── Component_Path.cs   ← 12 GH_Components, "03 | Path" or "Path" subcategory
│   ├── Component_File.cs   ← 2 GH_Components, "04 | File"
│   ├── Component_Control.cs← 3 GH_Components, "05 | Connect" (serial streaming)
│   ├── Component_Control2.cs ← legacy/scratch — entirely commented
│   ├── Component_Sim.cs    ← 2 GH_Components + custom GH_ComponentAttributes UI
│   ├── Component_CV.cs     ← 10 GH_Components, "07 | CV" (OpenCvSharp)
│   ├── Component_midi.cs   ← 2 GH_Components (DryWetMidi 4.x)
│   ├── DropShadow.cs       ← WinForms drop-shadow form
│   ├── RoundedRectangle.cs ← WinForms helper
│   ├── SimForm.cs/.Designer.cs/.resx ← WinForms manual jog panel (planned; chrome built, buttons unwired)
│   ├── Properties/
│   │   ├── AssemblyInfo.cs
│   │   └── Resources.resx + .Designer.cs   ← icons for every component
│   ├── Resources/          ← icons + photos
│   ├── bin/                ← Seastar.gha lives here (gitignored in CI; tracked here today)
│   └── app.config
├── TestDemo/               ← example .gh definitions; useful for verifying behavior
├── MigrationBackup/100abee1/Beaver/ ← stale, from an aborted NuGet upgrade. Do not use.
├── SeastarNC.sln
├── SPEC.md                 ← product spec
├── CLAUDE.md               ← this file
├── MODERNIZATION.md        ← Rhino 6 → 8 migration plan
└── README.md
```

## Build & run (current state)

- **Target framework:** `.NET Framework 4.8`. Old-style csproj (no SDK style).
- **References:** RhinoCommon, Grasshopper, GH_IO are HintPath'd to `C:\Program Files\Rhino 6\…`. **The repo does not build on a machine without Rhino 6 installed.** This is the single biggest pain point and the first thing modernization should fix.
- **NuGet packages:** Eto.Forms 2.7.5, Melanchall.DryWetMidi 4.0.0, OpenCvSharp4 4.8.0.20230708.
- **Other references:** Firefly.Bridge (HintPath into user's AppData), WIA (COM ref — dead code, drop it), `System.Data.SqlClient` (unused, imported by accident in `BeaverInfo.cs`).
- **Post-build step:** renames the output DLL to `Seastar.gha` and erases the `.dll`. Means you can't unit-test against the build output without renaming.

To rebuild today: open `SeastarNC.sln` in Visual Studio with Rhino 6 installed → Build. `Seastar.gha` lands in `Beaver/bin/`.

## Conventions in the existing code (descriptive, not prescriptive)

- **Namespaces are messy.** Three coexist: `Seastar` (data model), `SeastarGrasshopper` (most components), `SerialComponentLibrary` (`Connect`, `ReadWrite`, `Add2Queue`), `BeaverGrasshopper` (`BeaverInfo`). Don't normalize without testing — `BeaverInfo` returns the plugin name to Grasshopper based on its namespace.
- **`_underscore` prefix on parameter names** (`_target`, `_psc`) is used throughout the data model. Following the style helps PRs blend in.
- **Properties vs. fields:** the data model uses public mutable fields (`public Point3d? coordinate;`). Don't convert to properties as a stylistic cleanup — Grasshopper serialization and `Overlap`-style reflection paths may depend on them.
- **Heavy use of `Nullable<T>` value types** (`Point3d? coordinate`, `Plane? orientation`, …) to represent "this Block carries no coordinate / orientation". `null` is the API for "skip this field on emit".
- **Commented-out code is widespread.** Most of it is prior iterations of the same algorithm (e.g., `Path.JoinOld` and `Path.JoinOld2`). It's safe to delete during refactor but only after confirming the live path covers all cases.
- **Heavy reliance on Grasshopper auto-sliders** via `Extension.Slider` and `Extension.DropDown` — components paint helper sliders next to inputs when the input has no source. Be careful changing `RegisterInputParams` order; it shifts the slider layout offsets.

## Component GUIDs are load-bearing

Every `GH_Component` has a fixed `ComponentGuid` (e.g., `Connect` is `2B62BEA7-CF4B-41ef-BC7F-72C47AD37431`). These are baked into every existing `.gh` file. **Never change a GUID for an existing component**, even during rename/refactor — doing so silently breaks all user files. New components get fresh GUIDs.

## State management — read before touching `Connect`

- `Connect.thisPort` is `public static readonly` — singleton serial port shared across the canvas.
- All connection state (`N`, `lastNsent`, `ok`, `resend`, `busy`, `queue`, `logQueue`, `printerReady`, `firmwareInfo`) is `static`. This is intentional — `Add2Queue` and `ReadWrite` need to share it.
- `Connect.AddedToDocument` enforces "one per canvas" and pops a modal `Eto.Forms.MessageBox` if a second is dropped.
- `Connect.RemovedFromDocument` calls `ClosePort` — but if the user closes Grasshopper with the canvas still active, the port leaks. There is no `AppDomain.ProcessExit` hook.
- `ReadWrite.SolveInstance` calls `this.ExpireSolution(true)` at the end, creating a continuous re-solve loop. This is how live streaming works. Don't "fix" it.

## SPM kinematics — read before touching `Beaver.cs`

- The math follows Bai 2010 (paper cited in code at line 419). `α1`, `α2`, `γ`, `β` are link half-angles; `radius` is chassis radius. There's a `minVal = 0.001` floor on each in the constructor to avoid degenerate cases — keep it.
- `UpdateConfig` mutates: `targetPlane`, `axesU/V/W`, `angleA/B/C`, `homePlane`, `mountPlane`. It returns `bool` (false → outside workspace, angles are NaN). Callers must check.
- The `_moveToTarget` flag flips the kinematic convention (Z up vs. Z down). `Gcode.UpdateLines` passes `true` for emit and `false` for the preview pass. Mismatch = wrong angles output.
- `UpdateConfig` is **not thread-safe**. The Grasshopper solver serializes calls today; future async work must guard this.

## G-code emission — read before touching `Gcode.UpdateLines`

- The committed `Gcode.UpdateLines` (Beaver.cs ~3005) is the live path. The earlier `Gcode` constructor (~2735) contains a fully commented-out original implementation; keep the comment for now as a reference but the live code is `UpdateLines`.
- Unit scaling: scales the **coordinates** to mm based on `Rhino.RhinoDoc.ActiveDoc.ModelUnitSystem`, but does NOT scale feed rates or extrusion rates. The user's input is assumed mm/min and mm²/min regardless of Rhino unit. Worth flagging if you touch this.
- Bounds check: `config.Machine.Volume.IsPointInside(...)` skips out-of-volume points and **continues with the next Block** rather than erroring. Subtle: a printed path with stray points outside the volume silently drops them.
- Negative M values become G commands (`M-28` → `G28`). This is the encoding `PathAction` uses to mix G and M into a single list. Surprising; keep when refactoring.

## What's safe to drop during modernization

Confirmed dead / dropped per scope decision:
- `System.Data.SqlClient` import in `BeaverInfo.cs` (line 4). Unused.
- WIA COM reference in the csproj (lines 203-211). Unused.
- The entire `Component_Control2.cs` body is commented out.
- `MigrationBackup/` directory.
- The `Class Connect {}` empty stub in `Beaver.cs` line 3424 (separate from the real `Connect` in `Component_Control.cs`).
- The `Empty` GH_Component template (commented out) at the top of `Beaver.cs`.

Per user decision, **keep**: OpenCvSharp (CV components), DryWetMidi (MIDI components), Firefly.Bridge (sensor input).

## Sample / demo files

`TestDemo/` contains `.gh` files used to manually validate the components. Useful for regression-testing after a refactor:

| File | What it exercises |
|---|---|
| `testConnect.gh` | Serial connection + queue. |
| `testSim.gh`, `testPreview.gh` | Path preview + simulation. |
| `testSPM.gh`, `testSPM_2.gh` | SPM IK round-trip. |
| `testLogo.gh`, `testLogo_2.gh` | Path authoring from curves. |
| `testSpiral.gh` | Spiral / vase-mode style path. |
| `testMidi.gh`, `testMidi_2.gh` | MIDI → motion. |
| `Demo_DrawItDoIt.gh` | Live curve → serial. |
| `Demo_LeapMotion.gh`, `Demo_OSC.gh` | External input → live motion. |

These need Firefly and ghowl installed in Grasshopper to fully open.

## Watch out for / known landmines

- **`Path.cs` Join has both `Join` and three commented-out `JoinOld` / `JoinOld2` variants.** The current `Join` uses a flag-based bool loop with a hard-coded `d < 10000` failsafe. If you see a path silently truncated, check the failsafe trip.
- **`Block.M[i].Value < 0` emits `G<|n|>`.** When reading code that iterates `M`, always check the sign.
- **`Config.Settings` is `Hashtable`, not `Dictionary<string, string>`.** Lookups are `cfg.Settings["key"].ToString()`. Tolerate `null` returns.
- **`Component_Sim.PathSim` paints custom UI via `GH_ComponentAttributes`.** When refactoring for Eto / Rhino 8, this is the WinForms→Eto port hotspot.
- **`SimForm` is a planned manual-jog GUI, NOT a simulation panel** (despite the name — kept for now since renaming risks breaking serialized state). It's the chromeless WinForms window for clicking jog buttons (`±X/Y/Z/A/B/C`) and typing freeform G-code at a connected printer. The integration point is `SerialComponentLibrary.Add2Queue.AddToQueue(string, ref List<string>)` (public static, gates on `Connect.thisPort.IsOpen`). Today the chrome (`SimForm.cs`, `DropShadow.cs`, `RoundedRectangle.cs`, `RoundButton`) is built but `Button1_Click` is empty, no buttons wire to `Add2Queue`, and the Form is never instantiated from any GH_Component. See SPEC.md §5.9 for the planned design. The natural spawn point is a context-menu item on the `Connect` component ("Open Jog Panel"); the Form must be modeless and singleton-per-canvas.
- **Icon dependency on `Properties.Resources`.** Every component's `Icon` getter pulls from the generated `Resources.Designer.cs`. Resource keys collide with C# identifier rules (`cfgSave@2x.png` becomes `cfgSave_2x` in code) — `@` is URL-encoded as `%40` in the csproj file names. Be careful when renaming icons.
- **`Path.Join` with `_tolerance = double.MaxValue` is the documented escape hatch** for "just concatenate them in order, don't check endpoint proximity." Used by `Sim` components.

## When the user asks you to change code in this repo

1. Read SPEC.md first if you're new to the session.
2. If your change touches G-code emission, SPM kinematics, or serial I/O: reproduce against a `TestDemo/*.gh` before declaring done.
3. Component GUIDs are immutable. Component category names (`"Seastar"`) and subcategory names (`"05 | Connect"`) are part of the public API too — changing them moves components in the Grasshopper UI.
4. Keep the `_underscore` parameter convention in the data model. New code in `Component_*.cs` files can follow any modern C# convention.
5. The repo has no test suite. `TestDemo/*.gh` files are the closest thing to integration tests.

## Author / context

- Original author: Anthony Chu (`anthonychukh@gmail.com`).
- Companion firmware: github.com/anthonychukh/Repetier6X.
- Origin: SPACE10 research residency, summer 2019.
- License: MIT.
