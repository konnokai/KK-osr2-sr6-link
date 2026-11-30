# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

Links Koikatu/CharaStudio sex scenes to OSR2/SR6 (and other linear) hardware. Two **independent** programs that talk over a TCP socket:

1. **C# BepInEx plugin** (`plugin/Osr2_sr6_link.cs`) — runs *inside* CharaStudio. Samples character bone positions during animations and streams 6-axis motion to the desktop app.
2. **Qt C++ desktop app** (`qt/mainwindow.cpp` + widgets) — receives the motion, lets the user edit it, and drives hardware over serial / Intiface (Buttplug) / funscript export.

There is no shared code between the plugin and the app; the socket is the only contract. They have separate project files (`.csproj`/`.sln` for C#, `.pro` for Qt) built with different toolchains.

A third component, the **WPF/.NET 8 desktop app** (`wpf/`), is a port of the Qt app being brought to parity with it (it speaks the same socket protocol and reads the same `config.ini`). See "WPF app" below.

## Repository layout

One folder per component (file paths below are written relative to these):

- `qt/` — Qt C++ desktop app (`.pro`, `main.cpp`, `mainwindow.*`, the custom widgets, `mainwindow.qrc` + `icons/`).
- `plugin/` — C# BepInEx plugin (`Osr2_sr6_link.cs`, `kk_osr2_sr6_link.csproj`/`.sln`, `Properties/`).
- `wpf/` — WPF/.NET 8 app (`KKOsr2Sr6Link.Wpf/` app + `KKOsr2Sr6Link.Tests/`).

## Build

**Qt app** (qmake project `qt/Link_osr2_sr6_to_kk_studio.pro`):
- Open in Qt Creator, or: `qmake && make` (Qt 6, `core gui network serialport websockets widgets`, C++17).
- The `.pro` is the source of truth for which `.cpp`/`.ui`/`.qrc` files compile — `.sln`/`.csproj` are *not* for the Qt code.

**C# plugin** (`plugin/kk_osr2_sr6_link.csproj`, .NET Framework **4.8**, output type Library):
- Build with MSBuild / Visual Studio. Debug config writes the DLL straight into a local game install at `..\..\..\galgame\kk\Koikatu\BepInEx\plugins\` — that path is hardcoded and will only work on the original author's machine; adjust `<OutputPath>` if building elsewhere.
- References (`Assembly-CSharp`, `BepInEx`, `KKAPI`, `Timeline`, `UnityEngine`, `0Harmony`) all resolve via `HintPath` into that same game install. No NuGet.
- Release is the deployment configuration. Build with `dotnet build plugin/kk_osr2_sr6_link.csproj --configuration Release --no-restore`; the output is `plugin/bin/Release/KKS_osr2_sr6_link.dll`.
- The plugin target must remain `v4.8`. Deploy the Release DLL only after CharaStudio is closed, then restart CharaStudio so BepInEx reloads the plugin.

**WPF app** (`wpf/KKOsr2Sr6Link.Wpf/KKOsr2Sr6Link.Wpf.csproj`, .NET 8, `dotnet build` / `dotnet run`):
- Build the app in Release with `dotnet build wpf/KKOsr2Sr6Link.Wpf/KKOsr2Sr6Link.Wpf.csproj --configuration Release --no-restore`.
- `stage.ps1` (repo root) builds both in Release and copies them to `bin/`, laid out like the game root: `BepInEx/plugins/` gets only `KKS_osr2_sr6_link.dll` and `.pdb` (the other DLLs in the plugin output are game references), and `Link_osr2_sr6_to_kk_studio_wpf/` gets the whole WPF output folder. `-SkipBuild` only copies.
- After any build that produces new Release output (plugin or WPF), run `./stage.ps1 -SkipBuild` without asking, so `bin/` always holds the latest files. If you have not built yet, run `./stage.ps1` instead; it builds both projects first.
- xUnit tests in `wpf/KKOsr2Sr6Link.Tests/` — run Release tests with `dotnet test wpf/KKOsr2Sr6Link.Tests/KKOsr2Sr6Link.Tests.csproj --configuration Release --no-restore`. The plugin and Qt app have no tests; the WPF app does.

## Local DLL inspection

- When a game API or runtime field is uncertain, inspect the installed DLLs first; do not infer behavior from method names or a different game build.
- Load a DLL with PowerShell `[System.Reflection.Assembly]::LoadFrom(...)`, then use `GetType(...)`, `GetFields(...)`, `GetProperties(...)`, and `GetMethods(...)` to verify runtime names, visibility, signatures, and concrete generic types.
- To inspect side effects, read `GetMethodBody().GetILAsByteArray()`, decode `System.Reflection.Emit.OpCodes`, and resolve metadata operands through `Module.ResolveMethod`, `ResolveField`, `ResolveString`, and `ResolveType`.
- For this KKS install, use `F:\Koikatsu Sunshine\CharaStudio_Data\Managed\Assembly-CSharp.dll` and the matching BepInEx/KKSAPI assemblies as the reference source.
- Verify write targets and serialization layers before invoking game APIs. In the installed build, `Studio.Studio.SaveScene()` creates a new timestamped scene card, while direct `studio.sceneInfo.Save(scenePath)` writes only the scene PNG and can bypass the complete ExtendedSave / IDAT payload. To overwrite an existing card safely, keep the full save pipeline and redirect its final `SceneInfo.Save` path only after verifying the runtime patch order.
- In the installed build, `Studio.SystemButtonCtrl.OnClickSave()` calls the full `Studio.Studio.SaveScene()` first, then sets `Studio.NotificationScene.spriteMessage` and `waitTime = 1`, creates `Manager.Scene.Data(levelName = "StudioNotification", isAdd = true)`, and calls `Manager.Scene.LoadReserve(data, false)`. If saving is already handled elsewhere, reuse only this post-save notification sequence; do not call `OnClickSave()` again because it saves a second time. All Unity calls must stay on the main thread.
- Unity APIs must run on Unity's main thread. TCP/background handlers should queue work, and `Update()` should perform the reflected or inspected Unity call.

## Communication contract

- Plugin is the TCP **client**, the Qt or WPF app is the TCP **server**. Default `127.0.0.1:43846` (configurable both sides; the plugin resets a port outside 1–65535 to 43846). The default moved off `8000` because other local tools probe that port.
- Other programs may also connect to that port. The WPF `LinkServer` keeps every open connection and sends commands to one of them: the newest connection, or the most recent one that sent a valid plugin message (`path|...` or `clear`). When a connection closes, the server disposes it and falls back to the newest open one. `ClientDisconnected` is raised only when no connection is left.
- 6 axes follow the OSR2/SR6 / TCode convention used throughout the codebase:
  - `L0` insert (stroke), `L1` surge, `L2` sway
  - `R0` twist, `R1` roll, `R2` pitch
  - These names appear everywhere as parallel sets of variables/lists (`L0s`, `silderL0`, `scripter3L0`, `config_L0`, …). Changes to one axis almost always need to be mirrored across all six.
- Per "lovemaking mode" the plugin also tracks separate sample sets: default, `blowjob_*`, `breastsex_*`, `handjobL_*`, `handjobR_*`, `thighsex_*`, `buttsex_*`, `footjobL/R/B_*`, `armpitL/R_*` (the plugin's `Action_data` is the source of truth; the first five modes match `Lovemaking_data` in `mainwindow.h`). Every mode is sampled for every frame; the app picks one mode per scene part.
- Raw scene `.txt` lines have 75 fields: 0–8 default/body width, 9–32 the original four modes, 33–74 `thighsex`, `buttsex`, `footjobL`, `footjobR`, `footjobB`, `armpitL`, `armpitR`. Old 33-field files still load; the new modes stay empty until the scene is rescanned.
- Every message in both directions ends with `\n`. Receivers buffer the stream and split on `\n` (one socket read can hold several messages or part of one). The Qt app does not do this and no longer works with the current plugin; it is kept only as history.
- Plugin → app messages: `path|index|interval[|profileKey]` while a scene is loaded, and the bare word `clear` when the user clicks Init in Studio. The WPF app (`LinkServer.SceneCleared`) then drops its scene the same way a scene switch does: unsaved edits are discarded, and the outputs return to mid over 1 s. `interval` (seconds) sets the WPF `PlaybackEngine.IntervalMs`, the time between two frames sent to devices.
- App → plugin commands: `0:` play/pause, `1:<index>` seek, `2:<chara>` select, `3:<girl>-<boy>` show, `4:<girl>-<boy>` hide (`<boy>` is a `chaM_` or `chaP_` label; WPF `CharacterPair` accepts both), `5:<profileKey>` bind profile (empty key clears it; "unbind profile" in WPF sends it, and refuses to run while the plugin is disconnected because only the plugin can clear the key stored in the card).

## Qt app structure

`mainwindow.cpp` is large (~100k) and holds almost all logic: TCP server, serial port, Intiface websocket client, config (`QSettings`), scene-part editing, and funscript I/O. Custom widgets it composes:

- `Range_Silder` (`range_silder.*`) — per-axis min/max range control.
- `Overview_edit` (`overview_edit.*`) — whole-scene timeline split into parts; emits part add/del/select.
- `Scripter_edit3` (`scripter_edit3.*`) — the per-axis curve editor actually used by `MainWindow` (one instance per axis). It is the current version.
- `Scripter_edit` (`scripter_edit.*`) — older editor still in the `.pro` but **not** included by `mainwindow.h`; treat as legacy unless you confirm a live use.

Hardware outputs:
- **Serial** (`QSerialPort`) — TCode to OSR2/SR6.
- **Intiface Central / Buttplug** (`QWebSocket`, default `ws://localhost:12345`) — Handy and other linear devices; device list managed via the `Device` struct.
- **Funscript export** — `convertsr6sToFunscript()` writes per-axis `.funscript` files.

## WPF app

Port of the Qt app (`wpf/KKOsr2Sr6Link.Wpf/`). `MainWindow.xaml(.cs)` is the shell; `Engine/` holds the non-UI logic (`LinkServer`, `SerialOutput`, `ButtplugClient`, `PlaybackEngine`, `AppConfig` over `IniConfig`, scene parsing), `Controls/` the custom widgets (`RangeSlider`, `OverviewEdit`, `ScripterEdit`). Method comments cite the `mainwindow.cpp` lines they mirror — keep that cross-reference when porting more.

**Single instance** — `App.OnStartup` (no `StartupUri`) holds a named `Mutex`; a second launch signals the `EventWaitHandle` so the running window restores/activates, then exits. Two instances would fight over the TCP and serial ports.

`OverviewEdit` / `ScripterEdit` size themselves from `Values`. `Intervals` is the pixel width of one frame and is a `double`: `FitToWidth` sets it so the whole timeline fills the `ScrollViewer` exactly (an integer would round down and leave long scenes half as wide). Ctrl+wheel / Ctrl+Left/Right zoom multiplies or divides it by 1.25 (`TimelineZoom`), between the last fit width and 200 px. `Values` can be empty (scene switch calls `ClearActions`), so width math must clamp at 0 — a negative `Size` throws during measure.

In a curve, `-1` means "no point at this frame". Editor operations never turn the first or last frame into `-1`, but loaded files may already have `-1` there, so rendering must tolerate it (polylines come from `ScripterOps.Segments`). Assigning `ScripterEdit.Values` means a new list (scene switch, profile bind/create): the setter clears selection, rebuild times and undo. Mouse edits that change values (Shift+left/right drag, Ctrl+right add/delete) snapshot on mouse-down and push undo on mouse-up. `OverviewEdit.Values` is the same `List` instance as axis 0's editor, so edits (including undo) must mutate the list in place, never swap the instance. Horizontal moves (`ScripterOps.ShiftHorizontal`) read all source values before writing, so adjacent selected points keep their values.

File writes go through `AtomicFile`: write `<file>.tmp`, then move it over the target. `SceneFiles.SaveActionSet` writes all seven temp files before it replaces any target, so a failed write leaves the old action set unchanged (only a failure during the final renames can mix old and new files).

`ButtplugClient.Devices` is a read-only snapshot that the websocket thread replaces as a whole. Read it once into a local when you iterate. When the connection drops, the client clears the list and raises `DevicesChanged` and `Disconnected`.

**Localization** (`Localization/`) — runtime UI language switch, no restart:
- Strings live in swappable `ResourceDictionary` files `Strings.<lang>.xaml` (`en`, `zh-Hant`). XAML binds them with `{DynamicResource L.*}` (static UI) / `{DynamicResource St.*}` (status messages); swapping the merged dictionary updates everything live.
- `Loc.SetLanguage(lang)` swaps the dictionary; `Loc.T(key)` / `Loc.T(key, args)` resolve a string (or format one) from code. `MainWindow` aliases these as `L(...)`.
- Persisted in `config.ini` `[App]/language`; applied in the `MainWindow` ctor **before** `InitializeComponent` so `DynamicResource` resolves. The selector lives on PageSettings (`Language_Changed`).
- Adding a string: add the key to **both** dictionaries (a missing key falls back to the key text). Do **not** localize strings used as logic keys — lovemaking-mode values (`normal`/`blowjob`/…) and axis names (`L0`–`R2`) are matched/saved by their literal text. The mode dropdown keeps the key in `ComboBoxItem.Tag`; its `Content` is the localized `L.Mode*` label.

## Conventions / gotchas

- Filenames keep their original spelling: `range_silder` ("silder", not "slider"). Don't "fix" it — it's referenced everywhere.
- `MainWindow` is frameless with custom drag handling (`mousePressEvent`/`mouseMoveEvent` + `m_drag`), so window-chrome behavior is manual.
- The plugin uses old KKAPI/Timeline APIs required by Koikatu/BepInEx, but its project target is .NET Framework 4.8 — do not lower the target framework or upgrade references casually.
- `Collect_data` samples by **programmatically seeking** the Timeline (`Timeline.Seek` one interval per `Update` frame), not by live user playback. The six axes are geometry between bone world positions, which only exist after the pose is evaluated — you can't derive them from Timeline keyframes alone.
- Per-scan, bone `Transform`s are looked up **once** in `bone_cache` (keyed by the pair's `charas_name`, filled by `BuildBoneSet` in the `resampled` block). Don't reintroduce per-sample `GameObject.Find` in the sampling loop — it scans the whole scene 20×/sample/pair.
- The `ReceiveClient` socket listener runs on a **background** thread, sleeps when disconnected, and treats `Receive` returning 0 as a close. Keep it from busy-waiting (no tight loop without `Thread.Sleep`). It only enqueues received text into `pending_commands`; `Update()` drains the queue first thing each frame and runs `HandleCommand` on the main thread (commands call `Timeline.Play/Seek`, `GameObject.Find`, tree-node select/visibility).
- A Studio scene Clear (KKAPI `SceneOperationKind.Clear`, fired only for `InitScene` outside a load/import) calls `ClearLoadedScene()`: `scene_path` goes back to `"no"` and any pending profile save is dropped, so a later `5:` command cannot overwrite the previously loaded card. When linked, it also sends `clear` to the app (see "Communication contract"). `Update()` also stops a running scan while `scene_path == "no"`, and a `5:` command that arrives with no scene loaded is ignored (it would otherwise save into whatever card is loaded next).
- Studio names character roots `chaF_` / `chaM_` plus a 3-digit number (`Manager.Character.CreateChara` uses `no.ToString("000")`). Build names the same way; `HandleCommand` cuts 8 characters from the root name.
- A scan pairs every `chaF_` root with every `chaM_` root, and with the custom partner when it is set. With no pair (for example a scene with only female characters, including futa), the scan stops before writing and shows a message.
- **Custom partner** — a non-character male side (for example a creature item with an FK/IK rig). In the plugin settings the user selects one Studio node for each of five roles (penis, hips, thigh L, thigh R, head) and clicks "use selected". Each role reads the world position of the node's `guideObject.transformTarget`. Its pair name uses the token `chaP_001` (8 characters, like the `chaF_`/`chaM_` roots) with the penis node's name as the label, for example `YanHua(chaF_001)-canine(chaP_001)`. Commands `2:`/`3:`/`4:` act on the top tree ancestor of the penis node. "save to scene card" writes the five scene IDs (`GetSceneId()`) into the loaded card through the same full save as a profile bind. Loading a card maps them back through `loadedItems`; Import ignores them; Clear and deleting a node clear them.
- A scan writes its result to `<scene>.txt.tmp` and replaces `<scene>.txt` only when it finishes, so a failed or stopped scan keeps the old data. An exception during `Collect_data` stops the scan and shows a message; the sample drawer has a stop button while a scan runs.
- `scanning_mode` only ever takes the value 0; the "bisexual" buttons are unfinished and behave identically to "normal" (no `scanning_mode == 1` branch exists).
