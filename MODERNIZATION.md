# MODERNIZATION.md — Rhino 6 → Rhino 8 migration & refactor plan

> Status: planning document. **No code changes performed in this pass.**
>
> Scope chosen by user: target Rhino 8 (.NET 7 + Eto), generalize hardware with SPM kept as a preset, keep CV/MIDI/Firefly, drop dead refs. Review + spec only — this file proposes the work, doesn't execute it.

---

## TL;DR — order of operations

1. **Convert csproj to SDK style, multi-target `net48`+`net7.0`, switch Rhino refs to NuGet.** Pure build-system change; no behavioral risk. Unlocks everything else. (~1 day, isolated PR.)
2. **Upgrade NuGet packages** (Eto.Forms 2.7.5 → 2.11.0, OpenCvSharp4 4.8 → 4.11, DryWetMidi 4.0 → 8.0.3). DryWetMidi has the only real breaking-change surface; the others are drop-in. (~½ day.)
3. **Drop dead references**: `System.Data.SqlClient`, WIA COM ref, `Component_Control2.cs`, the empty `Connect {}` stub in `Beaver.cs`, `MigrationBackup/`. (~½ day, isolated PR.)
4. **Split `Beaver.cs`** into one file per class — same namespace, same public API. Compile-only refactor that makes everything that follows reviewable. (~½ day, mechanical.)
5. **Port WinForms UI to Eto.** `SimForm`, `DropShadow`, `RoundedRectangle`, the `RoundButton` subclass. This is the only hard blocker for cross-platform Rhino 8 on macOS, if that's ever in scope. (~2 days.)
6. **Tease out interfaces** for `IRotationAxes`, `IFirmwareProtocol`, `IMachineKinematics`. Behind interfaces, keep the existing classes as the default implementations. Sets up SPM-as-preset. (~2 days.)
7. **Fix the known bugs** surfaced in SPEC §12 (resend handling, `Connect` port leak on canvas close, `ok` parser, `Path.Bridge`/`TravelBridge`/`ToString` stubs). (~1-2 days as each is touched.)
8. **Replace `Connect`'s `ExpireSolution` busy-loop** with an event-driven `SerialPort.DataReceived` → `RhinoApp.InvokeOnUiThread` pattern (or a Rhino 8 idle hook). (~1-2 days, riskier — keep current behavior behind a feature flag during rollout.)

Items 1-5 are mechanical. Items 6-8 are design changes — do them only if you intend to maintain SeastarNC long-term.

---

## 1. Build system: SDK-style csproj + Rhino NuGet

### Current state
- `Beaver/Beaver.csproj` is MSBuild 2003 schema with `<TargetFrameworkVersion>v4.8</TargetFrameworkVersion>`.
- RhinoCommon, Grasshopper, GH_IO are HintPath'd to `C:\Program Files\Rhino 6\…`. **The repo does not build without Rhino 6 installed.**
- Every resource file is listed individually under `<ItemGroup>` (200+ lines).
- A post-build step (`Copy "$(TargetPath)" "$(TargetDir)Seastar.gha"` + `Erase "$(TargetPath)"`) handles the `.dll` → `.gha` rename.

### Target state
- SDK-style csproj (`<Project Sdk="Microsoft.NET.Sdk">`).
- Multi-target `net48;net7.0` while users still run a mix of Rhino 7 and Rhino 8.
- RhinoCommon and Grasshopper consumed via NuGet (`RhinoCommon 8.x`, `Grasshopper 8.x`) — both available since Rhino 7.4.
- Resources globbed automatically.
- Output name `Seastar.gha` set via `<TargetExt>.gha</TargetExt>` (or stay with the post-build copy if simpler).

### Sketch
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net48;net7.0</TargetFrameworks>
    <RootNamespace>Seastar</RootNamespace>
    <AssemblyName>Seastar</AssemblyName>
    <TargetExt>.gha</TargetExt>
    <UseWindowsForms>true</UseWindowsForms>  <!-- drop after Eto port -->
    <NoWarn>NU1701</NoWarn>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="RhinoCommon" Version="8.*" ExcludeAssets="runtime" />
    <PackageReference Include="Grasshopper" Version="8.*" ExcludeAssets="runtime" />
    <PackageReference Include="Eto.Forms" Version="2.11.0" />
    <PackageReference Include="Melanchall.DryWetMidi" Version="8.0.3" />
    <PackageReference Include="OpenCvSharp4" Version="4.11.0.20250507" />
    <PackageReference Include="OpenCvSharp4.runtime.win" Version="4.11.0.20250507" />
  </ItemGroup>

  <!-- Firefly.Bridge stays HintPath until/unless Firefly ships a NuGet -->
  <ItemGroup>
    <Reference Include="Firefly.Bridge">
      <HintPath>$(AppData)\Grasshopper\Libraries\Firefly.Bridge.dll</HintPath>
      <Private>False</Private>
    </Reference>
  </ItemGroup>
</Project>
```

### Risks
- **`ExcludeAssets="runtime"`** is critical — Rhino loads its own RhinoCommon at runtime; including it in the `.gha` will conflict.
- The post-build copy step doesn't survive verbatim — replace it with `<TargetExt>` or a `<Target>` element.
- Resource embedding (icons in `Properties/Resources.resx`) needs `<EmbeddedResource>` glob; verify auto-globbing finds them.

---

## 2. Package upgrades

| Package | Current | Target | Breaking? | Notes |
|---|---|---|---|---|
| Eto.Forms | 2.7.5 | 2.11.0 | Minor | `MessageBox.Show` signature change in some overloads; check `Connect.AddedToDocument` and `ReadWrite.AddedToDocument`. |
| OpenCvSharp4 | 4.8.0.20230708 | 4.11.0.20250507 | None expected | Add `OpenCvSharp4.runtime.win` runtime pack. |
| Melanchall.DryWetMidi | 4.0.0 | 8.0.3 | **Yes** | See below. |
| RhinoCommon | HintPath Rhino 6 | NuGet 8.x | None expected | Plug-in API stable across 6→7→8. Touch a couple of legacy `Rhino.UI` calls if any. |

### DryWetMidi breaking changes (v4 → v8)

The namespaces re-organized in v5:
- `Melanchall.DryWetMidi.Smf` → `Melanchall.DryWetMidi.Core` (MidiFile, etc.)
- `Melanchall.DryWetMidi.Smf.Interaction` → `Melanchall.DryWetMidi.Interaction` (Note, etc.)

Affected files:
- `Beaver.cs` line 16: `using Melanchall.DryWetMidi.Smf.Interaction;`
- `Component_midi.cs` lines 4-5: both `Smf` and `Smf.Interaction` usings.

Plus some method-signature changes — most notably around `MidiFile.Read()` overloads (now takes a `ReadingSettings` object). Verify against the `testMidi*.gh` demos after upgrade.

### Eto upgrade gotchas

Eto.Forms 2.11 supports both `net48` and `net6+`. The `MessageBox.Show(text, title, MessageBoxButtons, MessageBoxType)` overload is unchanged from 2.7. Should be drop-in for the two call sites.

### OpenCvSharp upgrade

4.11 keeps the `using OpenCvSharp;` namespace. Verify `VideoCapture`, `Mat`, `Cv2.WaitKey()`, color-space enums in `Component_CV.cs` haven't shifted. Spot-check by building.

---

## 3. Drop dead code & references

Per scope decision. Already enumerated in CLAUDE.md, repeated here for the PR description:

- **`BeaverInfo.cs` line 4**: `using System.Data.SqlClient;` — delete.
- **`Beaver.csproj` lines 203-211**: WIA COM reference — delete.
- **`Beaver.csproj` line 38-40**: Firefly.Bridge HintPath — keep but point to `$(AppData)`.
- **`Component_Control2.cs`** — entire file is commented out. Delete the file.
- **`Beaver.cs` lines 3424-3428**: empty `public class Connect {}` stub — delete.
- **`Beaver.cs` lines 44-74**: commented-out `Empty : GH_Component` template — delete.
- **`MigrationBackup/`** directory — delete.

Each deletion is reversible via git; do them in one PR titled "Drop dead code / refs" so the diff is one reviewable chunk.

---

## 4. Split `Beaver.cs` (3,884 lines) into per-class files

`Beaver.cs` mixes 13 unrelated classes (enums, Tool, SPM, SphericalAxes, RotationAxes, Machine, Config, Command, Block, Path, Gcode, MidiExtension, Extension, Resources). Splitting is a pure cosmetic refactor that makes every subsequent change reviewable.

Suggested split (keep `namespace Seastar` everywhere):

```
Beaver/Model/
├── Enums.cs              ← ToolType, ToolShape, DriveSystem, BedShape,
│                           MachineDefault, RAxesType, Info
├── Tool.cs               ← Tool class
├── Spm.cs                ← SPM (and the SPM math + workspace generator)
├── SphericalAxes.cs      ← SphericalAxes
├── RotationAxes.cs       ← RotationAxes + Euler helpers (RotateXYZ, RotateZXZ,
│                           GetXYZAngles, GetZXZAngles, RotatePlane)
├── Machine.cs            ← Machine class incl. DeltaForwardKinematics
├── Config.cs             ← Config + the four Setting enums
├── Command.cs            ← Command + GList + MList
├── Block.cs              ← Block
├── Path.cs               ← Path (rename collisions: namespace.Path vs System.IO.Path —
│                           keep aliased usings everywhere they meet)
├── Gcode.cs              ← Gcode emitter
└── MidiExtension.cs      ← MidiExtension

Beaver/Util/
├── Extension.cs          ← Slider, DropDown, expireOthers helpers
└── Resources.cs          ← ResourceManager wrapper
```

Mechanical. Compile, run `testSPM_2.gh` and `testConnect.gh`, ship.

---

## 5. WinForms → Eto port — and finish wiring the jog UI

Files using `System.Windows.Forms`:
- `SimForm.cs` + `SimForm.Designer.cs` + `SimForm.resx`
- `DropShadow.cs`
- `RoundedRectangle.cs`
- `Component_Control.cs` (uses `ToolStripDropDown` for the GH context menu — this is Grasshopper's `Menu_AppendItem` which is already cross-platform, **leave it**)
- `Component_Sim.cs` (custom `GH_ComponentAttributes` painting — uses `System.Drawing`, not WinForms; **leave it**)

So the actual WinForms surface is `SimForm` and its two helper controls. Port `SimForm` to an `Eto.Forms.Form` with the same buttons (`negX`, `posX`, `roundButton1`, `textBox1`) and event wiring. The `RoundButton : Button` custom control becomes a styled `Eto.Forms.Button` (Eto's `Button` exposes a `Style` hook).

**This PR is also where the jog UI gets wired up for the first time** — see SPEC.md §5.9 for the design. The chrome exists today but `Button1_Click` is empty and `Add2Queue` is never called from it. The Eto port is the natural moment to finish the integration; doing the chrome rewrite without the wire-up would leave the same stub in a new toolkit.

### Wiring scope, additive to the port

1. **Spawn point.** Add an `Open Jog Panel` context-menu item on the `Connect` component (or a new `JogPanel` component if it's preferable to expose it as a node). Spawning checks for an existing instance — modeless, singleton-per-canvas.
2. **Button → G-code.** Each directional button click formats a jog string and pushes it through `SerialComponentLibrary.Add2Queue.AddToQueue(string, ref List<string>)`:
   ```csharp
   void Jog(string axis, double signedStep, double feed) {
       var msg = new List<string>();
       Add2Queue.AddToQueue($"G91\nG1 {axis}{signedStep:F3} F{feed:F0}\nG90", ref msg);
   }
   ```
   `Add2Queue.AddToQueue` already gates on `Connect.thisPort.IsOpen`; mirror that in UI state so disconnected jog buttons render greyed out.
3. **Freeform text entry.** The existing `textBox1` becomes a one-line console: Enter submits `Add2Queue.AddToQueue(text, ref msg)` and clears. Up-arrow recalls history (local to the form).
4. **Step size + feed rate.** Persist as form-local state with two sliders or a small settings popover. Default `1 mm @ 1500 mm/min` for linear axes; `1 deg @ 30 mm/min` for `A/B/C` if `Machine.rAxes.type != None`.
5. **Quick-stop / home.** The central `roundButton1` becomes a labelled `Home` button: `Add2Queue.AddToQueue("G28", ref msg)`. A second emergency-stop affordance (`M112`) belongs in a context menu, not a primary button — too easy to misclick.
6. **Rotational axes.** If `Connect`'s last-known `Machine` has `rAxes.type != None`, show `±A/±B/±C` buttons in a second row. Otherwise hide them — UI is cleaner for the 3-axis case.

### Risk

Medium. Touching live machine control. Mitigations:
- Default step size small (1 mm); cap step from UI to a sane max so a user-typed value can't drive a head 1000 mm.
- Disable buttons whenever `Connect.busy` is true.
- Manual integration test against the prototype (or any Marlin printer on the bench) before merging — there's no unit-test substitute for "did the head actually move".

### Effort

Eto rewrite of `SimForm` + helpers: ~2 days as previously estimated.
Jog wire-up: ~1 day on top (button handlers, state, history, axis-aware rendering).
**Combined PR effort: ~3 days.**

If macOS support is not on the roadmap, the Eto rewrite can be deferred and the jog can be wired up in-place on WinForms first as a smaller ~1 day PR. The wire-up itself is toolkit-agnostic.

---

## 6. Interface extraction for the SPM-as-preset goal

Right now `Gcode.UpdateLines` has:
```csharp
switch (this.config.Machine.rAxes.type) {
  case RAxesType.SPM:          /* SPM IK */
  case RAxesType.SphericalAxes:/* Euler IK */
}
```

This pattern repeats in `PathPreview`, `PathSim`. To "generalize + keep SPM preset":

```csharp
public interface IRotationAxes {
    bool TryResolve(Plane target, out double a, out double b, out double c);
    bool IsInWorkspace(Plane target);
    Plane HomePlane { get; }
    Plane MountPlane { get; }
}

public sealed class SpmRotationAxes : IRotationAxes { /* existing SPM code */ }
public sealed class EulerRotationAxes : IRotationAxes { /* existing SphericalAxes code */ }
```

`Machine.rAxes` becomes `IRotationAxes`. The `RAxesType` enum and `RotationAxes` wrapper class disappear. The `switch` statements collapse into `rAxes?.TryResolve(...)`. New mechanisms (hexapod, gimbal, robot wrist) drop in without touching `Gcode`.

Same shape applies to firmware:
```csharp
public interface IFirmwareProtocol {
    string InitSequence { get; }
    string FormatLine(int n, string payload);   // includes checksum
    bool TryParseAck(string line, out int n);
    bool TryParseResend(string line, out int n);
    bool IsBusy(string line);
}

public sealed class MarlinRepetierProtocol : IFirmwareProtocol { /* current code */ }
```

`Connect` then takes an `IFirmwareProtocol` rather than hard-coding `Gcode.AddCheckSum` and string-parsing. Future Klipper/RRF support doesn't fork `Connect`.

**These changes are visible only to internal callers**. GH_Component public APIs and GUIDs stay identical, so users' `.gh` files keep working.

---

## 7. Bug fixes worth doing during the refactor

From SPEC.md §12:

| Bug | Location | Severity | Notes |
|---|---|---|---|
| `ok N` parsing breaks when `N` is missing or line has no trailing space | `Component_Control.cs:242` | Medium | `Convert.ToInt32(inData.Remove(0, 3))` is fragile. Use a regex `^ok(?:\s+N?(\d+))?`. |
| Resend handling commented out | `Component_Control.cs:374-407` | High for live use | Re-enable, send buffered lines on `resend N`. |
| Serial port leaks if Grasshopper closes mid-session | `Connect.RemovedFromDocument` only | Medium | Hook `Rhino.RhinoApp.Closing` or `AppDomain.CurrentDomain.ProcessExit` to call `ClosePort`. |
| `Path.Bridge`, `Path.TravelBridge`, `Path.ToString(Path, Config)` are empty stubs | `Beaver.cs:2663-2684` | Low (unused) | Either implement or delete. |
| `Block.ToGCode` orientation branch is a no-op | `Beaver.cs:1952-1961` | Low | `Gcode.UpdateLines` handles orientation correctly; the dead branch on `Block.ToGCode` should either match or be marked clearly as preview-only. |
| Gcode unit scaling scales coordinates but not feeds | `Beaver.cs:3027` onward | Medium | Document or fix: when Rhino is in meters, `F` values become wrong relative to scaled coordinates. |
| `Path.Join` failsafe `d < 10000` silently truncates | `Beaver.cs:2436` | Low | Raise the warning level when the failsafe trips. |
| `RotateXYZ` rotates in wrong order on intermediate axes | `Beaver.cs:1044-1054` | **Verify** | `RotationAxes.RotatePlane` rotates the local axis of each step using `pln.XAxis` etc. after the previous rotation; the comment claims "in this order" but Euler "XYZ extrinsic" vs "intrinsic" matters. Worth a unit test. |

The unit-test point is important: there is no test suite, so each of these "verify" items needs a tiny xUnit project against the data-model classes to nail down behavior before refactoring. Worth ~2 days to set up xUnit + a regression suite for `SPM.UpdateConfig`, `SphericalAxes.UpdateConfig`, `Block.ToGCode`, and `Gcode.AddCheckSum`.

---

## 8. Replacing the `ExpireSolution` busy-loop in `Connect`

`ReadWrite.SolveInstance` currently ends with `this.ExpireSolution(true);` — a tight self-recompute loop. It works, but it pegs the Grasshopper solver and means the UI is sluggish while streaming.

Better pattern for Rhino 8:
- Use `RhinoApp.Idle` or a `System.Threading.Timer` to wake at a fixed cadence (e.g., 50 ms).
- Subscribe to `SerialPort.DataReceived` (already done) and queue events for the timer to drain.
- Only call `ExpireSolution(false)` when the queue or log meaningfully changed (debounced).

This is the only suggestion that has a meaningful chance of breaking existing live-streaming workflows. **Implement behind a feature flag** (`Connect` menu item: "use legacy expire loop") and validate against `Demo_DrawItDoIt.gh` before flipping the default.

---

## 8a. Machine-config ingestion — plural importers

See SPEC.md §11.1 for full context. Summary: `ConfigINI` today reads a Slic3r `.ini` bundle and treats it as the source of both machine and print settings. In 2026 the rest of the slicer/firmware ecosystem has split these, and SeastarNC's non-FDM workflows mostly don't care about the print half.

### What to add

1. **`IMachineConfigSource` interface** behind `Machine` / `Config` construction:
   ```csharp
   public interface IMachineConfigSource {
       Machine LoadMachine();
       IReadOnlyDictionary<string, string> RawSettings { get; }
   }
   ```
2. **`ConfigFromPrinter` (new component)** — parse the existing `firmwareInfo` string (already populated by `Connect`'s `M115` probe at `Component_Control.cs:147`) plus a fresh `M503` query. Marlin's [EXTENDED_CAPABILITIES_REPORT](https://github.com/MarlinFirmware/MarlinDocumentation/blob/master/_gcode/M115.md) yields build volume, EEPROM, axis count, autoreport flags. `M503` dumps steps/mm, max feedrate, accel, bed dimensions. **This is the highest-value addition** because the current code already does the wire query and throws away the response.
3. **`ConfigKlipperCfg` (new component, optional)** — parse the INI-like `printer.cfg` from [`Klipper3d/klipper/config`](https://github.com/Klipper3d/klipper/tree/master/config). Yields kinematic type, steps/mm, max accel, build volume.
4. **`ConfigOrcaJson` (new component, optional)** — parse OrcaSlicer machine JSON ([format](https://github.com/OrcaSlicer/OrcaSlicer/wiki/How-to-create-profiles)). Cleaner schema than `.ini`; covers Bambu and growing list of community profiles.
5. **Retarget existing `ConfigINI`** to "print settings" semantics (layer height, feedrate, filament). Stop populating `Machine.SizeX/Y/Z` from it; that data should come from `ConfigFromPrinter` instead. Keep the component name and GUID — existing `.gh` files continue to work because the print-settings outputs are unchanged.

### Online databases worth pre-pointing users at

- [`prusa3d/PrusaSlicer-settings-non-prusa-fff`](https://help.prusa3d.com/article/profiles-for-3rd-party-printers_246178) — community-maintained INIs for ~80 third-party printers, MIT-licensed. Drop-in compatible with current `ConfigINI` once retargeted.
- [`Klipper3d/klipper/config`](https://github.com/Klipper3d/klipper/tree/master/config) — official Klipper printer/kit configs, well-vetted.
- [`OrcaSlicer/resources/profiles`](https://github.com/OrcaSlicer/OrcaSlicer/wiki/How-to-create-profiles) — JSON, includes Bambu and active community submissions.
- [`MarlinFirmware/Configurations`](https://github.com/MarlinFirmware/Configurations) — compile-time configuration for direct Marlin users.

### Effort

`ConfigFromPrinter` is ~½ day (the wire round-trip is already in place; just parse `firmwareInfo` and add an `M503` send). The two optional importers are ~1 day each (regex parser for Klipper, `System.Text.Json` for Orca). Retargeting `ConfigINI`'s outputs is ~½ day plus testing against `testConnect.gh`.

Risk: low. Strictly additive surface area; no GUID changes; existing `.gh` files keep working.

---

## 9. Other suggestions, smaller

- **Switch `Config.Settings` from `Hashtable` to `Dictionary<string, string>`** for type safety. Internal-only change.
- **Switch all `List<int?>` parallel-array M/P/S to a `List<(int M, int? P, int? S)>`**. Removes the silent length-mismatch class of bugs.
- **Use `System.IO.Path.Combine`** instead of manual `loc + "\\" + name + ext` in `Gcode.SaveFile`. Today this fails on macOS even if the rest builds (path separator).
- **Sign the `.gha`** for Rhino 8's plugin signing requirements on managed assemblies. Not strictly required but reduces friction for distribution.
- **Add a top-level CI workflow** (`.github/workflows/build.yml`) that does `dotnet restore && dotnet build` on Windows with the Rhino NuGets. The current "open VS, build" workflow can't catch regressions before commit.

---

## 10. What NOT to do

- **Don't rename `Beaver` → `Seastar` in code or namespace** during modernization. The plugin name to Grasshopper is supplied by `BeaverInfo.cs` — leave it alone, leave the namespaces alone. The user-visible name is already "Seastar" per `BeaverInfo.Name`.
- **Don't change any `ComponentGuid`.** Users' `.gh` files reference these.
- **Don't change component category strings** (`"Seastar"` tab, `"05 | Connect"` subcategory). Same reason.
- **Don't unify `Path` with `Polyline`** because Grasshopper has its own `Path` type (`GH_Path`) — the existing alias gymnastics work; renaming hurts more than it helps.

---

## 11. Effort estimate

| Stage | Effort | Risk | Can ship independently? |
|---|---|---|---|
| SDK csproj + Rhino NuGet | 1 day | Low | Yes |
| Drop dead code | ½ day | None | Yes |
| Package upgrades | ½ day (Eto, OpenCv); 1 day (DryWetMidi) | Low; Medium | Yes |
| Split `Beaver.cs` | ½ day | None | Yes |
| WinForms → Eto port + jog wire-up | 3 days (or 1 day for wire-up alone) | Medium | Yes (only Eto rewrite blocks macOS) |
| Add xUnit regression tests | 2 days | None | Yes (foundational; do early) |
| Bug fixes | 2 days | Low | Yes (per bug) |
| `IRotationAxes` / `IFirmwareProtocol` interfaces | 2 days | Medium | Yes (no external API change) |
| `ConfigFromPrinter` (M115 + M503) | ½ day | Low | Yes |
| Optional Klipper / Orca importers | 1-2 days each | Low | Yes |
| Replace `ExpireSolution` loop | 2 days | High | Behind feature flag |

**Total**: ~14 days of focused work for full modernization. Stages 1-4 alone (~3 days) unblock Rhino 8 users without any behavioral change.

---

## 12. Recommended PR sequence

1. **PR 1 — "Drop dead code"**: remove WIA, `SqlClient`, `Component_Control2.cs`, empty stubs, `MigrationBackup/`. No build system change.
2. **PR 2 — "SDK-style csproj + Rhino NuGet"**: convert csproj, switch to RhinoCommon 8 NuGet, multi-target `net48;net7.0`. Tested by build.
3. **PR 3 — "Package upgrades"**: bump Eto, OpenCv, DryWetMidi. The DryWetMidi work is the only material change; the others are version bumps. Test against `testMidi*.gh`.
4. **PR 4 — "Split Beaver.cs"**: file-per-class move with no logic change. Diff is large but mechanical; easy to review.
5. **PR 5 — "Add regression tests"**: xUnit project covering SPM IK, Euler IK, checksum, gcode emission.
6. **PR 6 — "Bug fixes"**: the §7 list, with new tests covering each.
7. **PR 7 — "Extract IRotationAxes / IFirmwareProtocol"**: interfaces + adapters. No external behavior change.
8. **PR 8 — "ConfigFromPrinter (M115 + M503 ingestion)"**: parse the existing `firmwareInfo` and add `M503` query. Highest-value addition because the wire round-trip is already in place; just stop discarding the response. See §8a.
9. **PR 9 — "Optional config importers (Klipper, OrcaSlicer JSON)"**: depends on PR 7's `IMachineConfigSource` interface. Skip if non-FDM workflows only.
10. **PR 10 — "Eto port of SimForm + wire jog buttons to Add2Queue"**: WinForms → Eto rewrite of the jog panel, plus finishing the long-pending integration so the buttons actually emit jog G-code through `Add2Queue`. See §5. If macOS support is off the table, ship the jog wire-up alone first (~1 day) and skip the Eto rewrite.
11. **PR 11 — "Idle-driven Connect (behind flag)"**: opt-in replacement of `ExpireSolution` loop. Ship as preview.

Each PR is reviewable in isolation; none requires the next to land.
