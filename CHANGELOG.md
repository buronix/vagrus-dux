# Changelog

## 0.8.1

- Fix missing routes when some event or quest markers take longer to become ready after being clicked. Dux remembers the click briefly and starts planning as soon as the Chart makes the destination available.
- Update the documented minimum requirement to Vagrus Mod Framework 1.39.5.

## 0.8.0

- Add **Spoiler: exact mission destinations**, an optional setting that routes directly to the original objective node when the game's marker or task exposes a unique destination. Disabled by default, with live switching and route recalculation.
- Make Safe Passage respond to campaign progress by evaluating the native Arenas Negras journal requirements. Allow routes through the area when those requirements prevent the denial event, including objectives stored in a separate narrative dependency block.
- Preserve settlement selections when the native Chart click changes the panel state.
- Extend optional navigation diagnostics with marker destinations, journal requirements and route exclusions due to Safe Passage.

## 0.7.1

- Expose discovered settlement selection for Quaestor's optional departure integration.
- Respect visible quest marker selections even when the underlying node has no separate Chart POI.
- Clear the previous route overlay as soon as a new destination is selected, including when recalculation is delayed.
- Capture marker visibility before the native click handler changes the Chart state.

## 0.7.0

- Enable Safe Passage by default to avoid approaches affected by the Arenas Negras denial event.
- Add a live Safe Passage checkbox in Krugmods' Vagrus Mod Configuration Menu. The menu is required to change this option in-game.

## 0.6.0

- Exclude roads through nodes unavailable at the current build access level.
- Prefer a longer continuous visible approach when routes have the same movement cost.
- Among fully visible routes with the same movement cost, prefer the shortest distance on the map.
- Stop the route overlay at the first road the map cannot draw.
- Include each shared document once in the release archive.

## 0.5.5

- Install Dux by extracting the release ZIP next to the game executable.
- Bundle the C# source and direct .NET build instructions. The installation and build scripts are available in the source repository.

## 0.5.4 - Prerelease

- Bundle the Dux source, build scripts, SDK version and license notices alongside the plugin.
- Link the release tag and build commit from the package. Publish SHA-256 checksums for the ZIP and its DLL with the release.

## 0.5.3 - Prerelease

- Plan routes towards visible quest and event markers when their search areas contain no discovered entry, using the marker's anchor.
- Report the first skipped road in the overlay diagnostics, including roads beyond the movement budget and undiscovered roads.

## 0.5.2 — Prerelease

- Keep route colours stable while the caravan is moving and recalculate after it stops.
- Log movement transitions and per-segment costs and colours when navigation diagnostics are enabled.

## 0.5.1 — First functional release

Vagrus Dux adds route planning to Vagrus - The Riven Realms. Pick a destination in the Chart, then return to the travel map to see how far your comitatus can travel today.

### Features

- Plan a lowest-cost route to a settlement or a visible quest or event marker using the game's road costs.
- Route to the cheapest known entry into a quest or event search area. Keep the current destination if the area has no usable entry yet.
- Highlight known roads within the day's movement budget. Green shows normal movement, yellow shows the first march tier, and violet shows the remaining march allowance.
- Refresh the route as you move, take a detour, camp or change your available movement.
- Keep diagnostic traces and graph export off by default.

### Installation

Install [Vagrus Mod Framework](https://www.nexusmods.com/vagrustherivenrealms/mods/4) first and launch Vagrus once. Close the game, then extract the Dux ZIP next to Vagrus.exe. The archive installs VagrusDux.dll under BepInEx/plugins/VagrusDux/ and contains only Dux files.

See the [README](https://github.com/buronix/vagrus-dux#readme) for gameplay screenshots and installation details.

## 0.5.0

- First package under the **Vagrus Dux** name, based on the Route Navigator prototype tested in-game.
- Route to Chart locations and search areas and highlight known road segments within the movement budget.
- Use yellow for march costs up to half of the effective allowance, rounded up.
- Add a .NET 6 SDK project, Windows and Linux build scripts, and a ZIP for Windows and Proton.
