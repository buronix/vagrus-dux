![A hooded Dux guide leads a caravan past desert city walls](https://raw.githubusercontent.com/buronix/vagrus-dux/main/assets/dux-banner.png)

# Vagrus Dux

[View Vagrus Dux on Nexus Mods](https://www.nexusmods.com/vagrustherivenrealms/mods/28)

*Dux viae*, guide of the road. A route planner for **Vagrus – The Riven Realms**.

Pick a settlement or a visible quest or event marker in the Chart, then return to the travel map. Dux finds the lowest-cost route using the game's road costs and access rules. When routes cost the same, it prefers the one with the longest continuous visible approach. Among fully visible routes of equal cost, it prefers the shortest distance on the map. The overlay highlights a continuous stretch within the current day's budget.

| Colour | Movement budget |
| --- | --- |
| Green | Normal movement |
| Yellow | Up to half of the effective maximum march allowance, rounded up |
| Violet | The rest of the available march allowance |

Dux holds the route highlight steady while the caravan is moving and recalculates when it stops. Camping and other changes to available movement also trigger recalculation. For a marker with a search radius, it routes to the lowest-cost known entry inside the area. When the area has no known entry, Dux plans towards the visible marker's anchor if available. The colours describe the movement budget. Actual camp effects depend on the comitatus and its actions.

Quaestor can optionally select the next Cursus settlement when the caravan leaves a settlement. Enable **Dux integration** in Quaestor's Mods settings. Dux treats that destination like a Chart selection.

## Spoiler destinations

Enable **Spoiler: exact mission destinations** in Options → Mods → Vagrus Dux to route directly to the original objective node when the native marker or task exposes one. This may reveal hidden quest locations. The setting is off by default and changes recalculate the selected route. For objectives without a unique known target, Dux uses the ordinary search area. Events may still have other prerequisites or several possible trigger locations.

## Safe Passage

Safe Passage is enabled by default. Dux avoids approaches where Arenas Negras can deny passage. During testing, entering Negrasborder4 triggered that event and cost one point of morale and one remaining march point. Dux uses the event's area and node exceptions when planning. It checks the event's journal requirements as your campaign progresses, allowing passage when those requirements prevent the denial. Protection remains active whenever the denial can still occur or the requirements cannot be resolved. If no eligible route remains, the route highlight clears.

To turn Safe Passage off or back on from the game, go to **Options → Mods → Vagrus Dux → Safe Passage**. Changes recalculate the current route without restarting. The checkbox requires [Vagrus Mod Configuration Menu by Krugmods](https://www.nexusmods.com/vagrustherivenrealms/mods/5).

## Gameplay screenshots

| Route from Mirage towards Crystal | March after normal movement runs out |
| --- | --- |
| [![Known road segments from Mirage towards Crystal highlighted in green and yellow](https://raw.githubusercontent.com/buronix/vagrus-dux/main/assets/screenshots/mirage-to-crystal.png)](https://raw.githubusercontent.com/buronix/vagrus-dux/main/assets/screenshots/mirage-to-crystal.png) | [![Vagrus travel HUD showing zero normal movement and six march points, with yellow and violet route segments](https://raw.githubusercontent.com/buronix/vagrus-dux/main/assets/screenshots/march-only-overlay.png)](https://raw.githubusercontent.com/buronix/vagrus-dux/main/assets/screenshots/march-only-overlay.png) |

| Quest area on the Chart | Travel map overlay |
| --- | --- |
| [![Blue quest area marker on the Chart near Ash and Sun Rock](https://raw.githubusercontent.com/buronix/vagrus-dux/main/assets/screenshots/chart-quest-area.png)](https://raw.githubusercontent.com/buronix/vagrus-dux/main/assets/screenshots/chart-quest-area.png) | [![Green, yellow and violet route segments on the travel map north of Mirage](https://raw.githubusercontent.com/buronix/vagrus-dux/main/assets/screenshots/travel-map-overlay.png)](https://raw.githubusercontent.com/buronix/vagrus-dux/main/assets/screenshots/travel-map-overlay.png) |

## Requirements

- [Vagrus – The Riven Realms](https://store.steampowered.com/app/909660/Vagrus__The_Riven_Realms/) and [BepInEx 6 for Unity IL2CPP, Windows x64](https://docs.bepinex.dev/master/articles/user_guide/installation/unity_il2cpp.html). The development setup used BepInEx 6.0.0-be.785.
- [Vagrus Mod Framework by Krugmods](https://www.nexusmods.com/vagrustherivenrealms/mods/4) version 1.38.1 or later is required. It provides the BepInEx 6 Unity IL2CPP environment that Dux uses, including HarmonyX and Il2CppInterop. Dux is a C# plugin that loads directly through BepInEx.
- The Safe Passage checkbox requires a separate install of [Vagrus Mod Configuration Menu](https://www.nexusmods.com/vagrustherivenrealms/mods/5). With the default setting, Dux can be used without the menu.
- On Linux and Steam Deck, use the Windows build of Vagrus through Proton with the same ZIP. Force Proton in Steam under **Properties → Compatibility** and set the launch option below. This package targets that setup. Dux has been tested in-game on Windows, with Proton testing still pending.

```text
WINEDLLOVERRIDES="winhttp=n,b" %command%
```

## Install

1. Follow the [Vagrus Mod Framework installation instructions](https://www.nexusmods.com/vagrustherivenrealms/mods/4) and launch Vagrus once so BepInEx can generate the interop assemblies. If the framework already works in your game, keep that installation.
2. Close Vagrus.
3. Download `vagrus-dux-<version>.zip` from [Releases](https://github.com/buronix/vagrus-dux/releases) and extract it next to `Vagrus.exe`. The plugin is installed as `BepInEx/plugins/VagrusDux/VagrusDux.dll`.

The Dux ZIP contains only Dux files. It leaves the framework, the BepInEx loader and other mods in place.

If you are upgrading an older development build, move any `VagrusRouteNavigator.Diagnostics.dll` out of `BepInEx/plugins/` before launching the game.

To uninstall, remove `BepInEx/plugins/VagrusDux/` and `Mods/VagrusDux/`.

## Build and package

Install the [.NET SDK 6.0.428 for Windows or Linux](https://dotnet.microsoft.com/en-us/download/dotnet/6.0). The SDK-style project at `src/Dux/Dux.csproj` targets `net6.0` for the BepInEx runtime. It references the local installation's `BepInEx/core/` and `BepInEx/interop/` assemblies. On Linux, point the build at the Windows game directory used by Proton or a local copy of those references.

```powershell
$env:VAGRUS_GAME_DIR = 'C:\Steam\steamapps\common\Vagrus - The Riven Realms'
dotnet build src/Dux/Dux.csproj -c Release -t:PackageMod
```

```bash
export VAGRUS_GAME_DIR="$HOME/.local/share/Steam/steamapps/common/Vagrus - The Riven Realms"
dotnet build src/Dux/Dux.csproj -c Release -t:PackageMod
```

Run these packaging commands from the repository root. To build the bundled source from the extracted release, use the same dotnet command without -t:PackageMod. The build creates a ZIP in `dist/` under that working directory. When rebuilding from an extracted release, keep the parent `VagrusDux/` directory intact. It contains the README, changelog, license and third-party notices that the package includes once. The source bundle includes the project, C# files and pinned SDK version. Game and BepInEx assemblies are resolved from your local installation. To record the source commit when rebuilding a release, pass `-p:SourceRevisionId=<commit>` using the commit from `SOURCE.txt`.

## Verify a release

`BepInEx/plugins/VagrusDux/SOURCE.txt` links to the version tag and records the commit for published builds. Open that tag to compare the bundled source. The release notes list SHA-256 checksums for the ZIP and its embedded `VagrusDux.dll`.

| Release | VirusTotal report for the release ZIP |
| --- | --- |
| [Latest release](https://github.com/buronix/vagrus-dux/releases/latest) | [vagrus-dux-0.7.1.zip analysis](https://www.virustotal.com/gui/file/0144b9ab0c783092dd1cf2f5e14a74d097ef842707770594726bf445fd5504b3) |

```powershell
Get-FileHash -Algorithm SHA256 .\vagrus-dux-0.7.1.zip
```

```bash
sha256sum vagrus-dux-0.7.1.zip
```

## Local diagnostics

The default configuration logs a startup message and warnings or errors when needed. The navigation hooks remain active. Diagnostic-only hooks for travel clicks, native route colours, Chart previews and camp are enabled on demand, with logs written locally to `BepInEx/LogOutput.log`.

After the first launch, edit `BepInEx/config/local.vagrus.route-navigator.diagnostics.cfg` and restart the game. Use the same DLL for development and play.

```ini
[Diagnostics]
Enabled = true
TraceCamp = true
```

With diagnostics enabled, set `TraceCamp = false` for route logs only. `NAV_OVERLAY_MOTION` records movement transitions. `NAV_OVERLAY` records the cost, cumulative cost and colour of each highlighted segment. Set `Enabled = false` to return to the default. The separate `[Graph]` setting `ExportOnLoad` defaults to `false`. Set it to `true` only when you want a local graph snapshot under `BepInEx/config/VagrusRouteNavigator.Diagnostics/`.

## Source and credits

- `RouteDiagnostics.cs` registers the BepInEx plugin and the Harmony hooks.
- `RouteSearch.cs` finds shortest routes and computes movement budgets.
- `RouteNavigator.cs` tracks the destination and draws the travel overlay.
- `ChartMarkerTargets.cs` resolves points and search areas from the Chart.
- `CampDiagnostics.cs` and `GraphExport.cs` provide optional developer tools.

Thanks to **Krugmods** for [Vagrus Mod Framework](https://www.nexusmods.com/vagrustherivenrealms/mods/4) and [Vagrus Mod Configuration Menu](https://www.nexusmods.com/vagrustherivenrealms/mods/5), the BepInEx, HarmonyX and Il2CppInterop contributors, and **thept01** for the [community map](https://github.com/thept01/vagrus-interactive-map).

See [LICENSE](LICENSE) and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for licenses and credits. The [Nexus Mods listing text](https://github.com/buronix/vagrus-dux/blob/main/docs/nexus-mods.md) and its [thumbnail](https://github.com/buronix/vagrus-dux/blob/main/assets/dux-nexus-thumbnail.png) are available in this repository.
