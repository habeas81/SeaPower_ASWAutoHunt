# CLAUDE.md

Sea Power (Steam app 1286220) mod: airborne ASW automation. It plans sonobuoy patterns, splits them across aircraft,
queues the drops with the game's own orders, and automatically fixes/prosecutes submarine contacts.
Published on Steam Workshop as "ASW Find, Fix and Prosecute (Beta)" (item 3827859308).

Release-prep rules live in @AGENTS.md.

## Build and run

- `dotnet build` (or VS Code Ctrl+Shift+B). Targets `netstandard2.1`, needs .NET SDK 10.
- References game/loader DLLs by absolute path: `GameDir` and `AnchorChainDll` in [SeaPower_ASWAutoHunt.csproj](SeaPower_ASWAutoHunt.csproj). Builds fail if the game or Anchor Chain is not installed there.
- PostBuild copies the DLL plus everything in `workshop/` into `dist/ASWAutoHunt/` and into the game's `Sea Power_Data/StreamingAssets/ASWAutoHunt/`. Anything put in `workshop/` ships to players.
- Runtime: Sea Power 0.9.0+, Anchor Chain 1.2.0 (with its 1.2.0 preloader) on BepInEx 5.4.x. Enable the mod in the in-game Mods menu and restart.
- **No automated tests.** Verification = a clean build, then manual in-game checks. Read `BepInEx\ASWAutoHunt.log`: every Harmony patch class logs `Patched OK` / `Patch FAILED` at start-up, plus planning, drops, detections and assignments.
- Config: `BepInEx\config\com.habeas81.seapower.aswautohunt.cfg` (`[Patterns] BuoyRangeFactor` 0.3 to 1.5, `[Logging] PerfMonitor`). Read in `Plugin.ReadPerfConfig`.
- Publishing: VS Code task "Build and Publish to Workshop" runs [scripts/Publish-Workshop.ps1](scripts/Publish-Workshop.ps1) (steamcmd, settings in [scripts/publish.json](scripts/publish.json)). It uploads `scripts/changenote.txt` as the change note and `scripts/workshop_description.txt` as the description. Never run it without being asked; it needs the user's Steam login.

## Versioning

Version string lives in two code places that must match: `Plugin.PLUGIN_VERSION` in [Plugin.cs](Plugin.cs) and `<Version>` in the `.csproj`. Patch notes go only in [scripts/changenote.txt](scripts/changenote.txt); [scripts/workshop_description.txt](scripts/workshop_description.txt) and [README.md](README.md) describe current features and are updated when features change (see AGENTS.md). [workshop/_info.ini](workshop/_info.ini) holds the in-game mod name/description and supported game version.

## Architecture

All code is in namespace `ASWAutoHunt`, flat in the repo root. Mostly static classes holding per-unit state in dictionaries keyed by `ObjectBase`.

| File | Role |
|---|---|
| [Plugin.cs](Plugin.cs) | `AnchorChainEntry` (`[ACPlugin]`, `IAnchorChainMod`) calls `Plugin.Init`: creates log, applies every `[HarmonyPatch]` class **one at a time** (a failing patch is logged and skipped, not fatal), reads config, starts `Perf`. |
| [PatternPlanner.cs](PatternPlanner.cs) | Pure geometry, no game orders. Buoy ranges read from game data (`NominalKm`/`CanListen`/`CanPing`: ammo `_sonarList` -> `SonarParameters`), hex/barrier spacing, great-circle math (`DistNm`, etc.), land filtering, pattern builders (`GridAtDatum`, `GridAlongRoute`, `Corridor`, `Line`, `Ring`), drop ordering (nearest-neighbour + 2-opt), and `Split` (divides points among `Carrier`s by position/speed/load, then rebalances). Tunables are constants at the top. |
| [AswUi.cs](AswUi.cs) | `AswPlanner`: owns per-aircraft `Plan`s, partners ("Share with..."), hunters; `Assign` builds and splits a pattern, draws `MarkerDrawing` map markers, queues drops via the game's attack-at-waypoint tasks; `Tick` tracks progress, detects interrupted queues (`Resume`), and hands off to `ContactResponse`. `AswPickState` is the map click interaction state. Harmony patches: right-click context menu (`AswMenuPatch`), bottom-bar ASW button (`AswBottomBarPatch`), and per-frame ticks on `Aircraft`/`Helicopter.OnFixedUpdate`. |
| [ContactResponse.cs](ContactResponse.cs) | Find/fix/prosecute state machine per hunter (`Suspending`, `Dropping`, `Assessing`, `Returning`). Works only from the side's plotting table: never use the contact's true type (`IsPlottedSubContact`: submarines and unidentified biologics look alike). Engages once the 95% ellipse fits the fix sensor (pinging-buoy cluster or dipping sonar). Gated by `AswSettings` Auto Fix / Auto Prosecute plus weapons status (attack needs Auto Prosecute and Free; Hold = nothing). Only the player's side, and only aircraft the mod assigned or opted in. `StatusOf` feeds map labels. |
| [AswSettings.cs](AswSettings.cs) | Auto Fix / Auto Prosecute: global defaults (config `[Contact response]`, "All aircraft" menu) and per-aircraft overrides. Aircraft take the globals when first seen; a global change moves aircraft that still had the old value. |
| [MapStatus.cs](MapStatus.cs) | Patches `MapUnitViewModel.ContactInfoLine4` getter to show "ASW Searching/Fixing/..." on the unit's map label. |
| [BuoyTimeCompression.cs](BuoyTimeCompression.cs) | Prefix/postfix on `WeaponSystemHardpoint` so sonobuoy drops do not cap the player's time compression. |
| [ModLog.cs](ModLog.cs) | Dedicated log file mirrored to the BepInEx log. Must never throw. |
| [Perf.cs](Perf.cs) | Opt-in profiler: wraps every installed patch method with a stopwatch, logs a `PERF` block every 30 s. |

Flow: menu/bottom bar -> `AswPlanner.Begin` -> `AswPickState` (map clicks) -> `AswPlanner.Assign` -> `PatternPlanner` builds + `Split` -> drops queued as native orders -> per-frame `AswPlanner.Tick` -> `ContactResponse.Tick` on contacts -> resume the interrupted pattern.

## Working on game internals

- Game types (`ObjectBase`, `Aircraft`, `Helicopter`, `GeoPosition`, `WeaponSystemHardpoint`, view models in `SeapowerUI.ViewModels`) come from `Seapower-Scripts.dll`. A decompile of the installed build lives outside the repo at `..\SeaPower_decomp_v0.9.3\` (see its `SOURCE.txt`; `Seapower-Scripts.decompiled.cs` is one file for grep). Check its SHA256 against the installed DLL after a game update. Decompiled output (e.g. `SeaPowerFighterAI_decomp/`) and any `*.dll`/`*.pdb`/`*.exe` must never be committed (enforced in `.gitignore`).
- Patches target private methods by string name (e.g. `"GetContextMenuItems"`, `"PrepareEngageParameters"`); game updates can silently break them. Check the `Patched OK/FAILED` lines after a game update.
- The map is a globe: use the great-circle helpers in `PatternPlanner`, not flat x/y math.
- Prefer driving the game's own orders/tasks (as the existing code does) over moving units directly.
- Patch code runs every frame for every aircraft; keep `Tick` paths cheap (the code throttles with `NextCheck`/`ScanSec`-style timers and shared caches).
- Code style: `//` comments explaining the "why" above classes and non-obvious logic, tunables as `const` at class top with trailing comments, Allman braces. No em dashes in docs or player-facing text.
