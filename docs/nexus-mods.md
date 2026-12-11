# Vagrus Dux

## Short description

Route planner for Vagrus. Highlights travel within normal movement and both march tiers. Safe Passage avoids approaches affected by the Arenas Negras denial event.

## Full description

*Dux viae*, guide of the road. Pick a destination in the Chart and see which roads your comitatus can travel today.

## What it does

- Select a settlement or a visible quest or event marker in the **Chart**, then return to the travel map.
- Dux uses the game's road costs to find the lowest-cost route. It highlights known road segments within your current movement budget.
- **Green** is normal movement. **Yellow** uses up to half of your effective maximum march allowance, rounded up. **Violet** uses the rest of the available march allowance.
- Dux keeps the route highlight steady during travel and refreshes it when the caravan stops, camps or changes its available movement.
- For a marker with a search radius, Dux chooses the cheapest known entry into the area. When the area has no known entry, Dux plans towards the visible marker's anchor if available.

## Safe Passage

Safe Passage is enabled by default. It avoids approaches where the Arenas Negras denial event can interrupt your journey. In testing, entering Negrasborder4 triggered that event and cost one morale and one remaining march point. Dux uses the event's area and node exceptions when choosing a route.

Install [Vagrus Mod Configuration Menu by Krugmods](https://www.nexusmods.com/vagrustherivenrealms/mods/5) to change Safe Passage from **Options → Mods → Vagrus Dux**. Switching the checkbox recalculates the current route without a restart.

On Windows build 26930553 with Vagrus Mod Framework 1.38.1, the framework can fail while opening Options → Mods. If the tab is empty, the default Safe Passage setting remains enabled.

## Gameplay screenshots

- [Route from Mirage towards Crystal](https://raw.githubusercontent.com/buronix/vagrus-dux/main/assets/screenshots/mirage-to-crystal.png) showing normal movement and the first march tier.
- [Quest area on the Chart](https://raw.githubusercontent.com/buronix/vagrus-dux/main/assets/screenshots/chart-quest-area.png) showing the blue search radius.
- [Travel map overlay](https://raw.githubusercontent.com/buronix/vagrus-dux/main/assets/screenshots/travel-map-overlay.png) showing all three movement colours.
- [March after normal movement runs out](https://raw.githubusercontent.com/buronix/vagrus-dux/main/assets/screenshots/march-only-overlay.png) showing the remaining march points and the highlighted road.

## Requirements and installation

1. Install [Vagrus Mod Framework by Krugmods](https://www.nexusmods.com/vagrustherivenrealms/mods/4) version 1.38.1 or later following its instructions. It supplies the BepInEx 6 Unity IL2CPP setup used by Dux.
2. Launch Vagrus once with the framework installed, then close the game.
3. Extract the Dux ZIP into the folder containing `Vagrus.exe`. The plugin is installed as `BepInEx/plugins/VagrusDux/VagrusDux.dll`.
4. Open the Chart, select a destination and return to the travel map.

The default Safe Passage setting works with the framework alone. The ability to disable or re-enable it from Options requires [Vagrus Mod Configuration Menu](https://www.nexusmods.com/vagrustherivenrealms/mods/5).

The ZIP contains Dux files only. Install the framework and the configuration menu from their own pages. To uninstall Dux, close the game and remove `BepInEx/plugins/VagrusDux/` and `Mods/VagrusDux/`.

The package includes the C# source and build instructions under `BepInEx/plugins/VagrusDux/src/`. Open `SOURCE.txt` alongside the DLL for the source tag and commit, and use the [GitHub release notes](https://github.com/buronix/vagrus-dux/releases) to verify the ZIP and DLL SHA-256 checksums.

Each VirusTotal report applies to the ZIP with the matching SHA-256 in the GitHub release notes.

- [vagrus-dux-0.7.0.zip VirusTotal report](https://www.virustotal.com/gui/file/46178e90ec07886fe884ee710237384642e4069cb46c80edc76d6dbbc31556d1) · [v0.7.0 release notes](https://github.com/buronix/vagrus-dux/releases/tag/v0.7.0)
- [vagrus-dux-0.6.0.zip VirusTotal report](https://www.virustotal.com/gui/file/9b5dcb63edfd652cea474795a1c9d7c5f6bd74703f84fa968a9638ecdb94a4df) · [v0.6.0 release notes](https://github.com/buronix/vagrus-dux/releases/tag/v0.6.0)
- [vagrus-dux-0.5.5.zip VirusTotal report](https://www.virustotal.com/gui/file/357ed45f5571307dfb71c1ce3e9b522427797cc079b0354b6703f0a562f36678) · [v0.5.5 release notes](https://github.com/buronix/vagrus-dux/releases/tag/v0.5.5)
- [vagrus-dux-0.5.4.zip VirusTotal report](https://www.virustotal.com/gui/file/b16b2e2553510e43178979e9a705f98323d6c4833bcf179a1b62bf4d2d443e0b) · [v0.5.4 release notes](https://github.com/buronix/vagrus-dux/releases/tag/v0.5.4)

On **Linux or Steam Deck**, use the Windows build of Vagrus through Proton. Follow the framework's Proton instructions, including the Steam launch option `WINEDLLOVERRIDES="winhttp=n,b" %command%`. Dux was tested in-game on Windows. The Proton setup has yet to be verified in-game with Dux.

## Credits and license

Thanks to **Krugmods** for [Vagrus Mod Framework](https://www.nexusmods.com/vagrustherivenrealms/mods/4) and [Vagrus Mod Configuration Menu](https://www.nexusmods.com/vagrustherivenrealms/mods/5), the [BepInEx](https://github.com/BepInEx/BepInEx), [HarmonyX](https://github.com/BepInEx/HarmonyX) and [Il2CppInterop](https://github.com/BepInEx/Il2CppInterop) contributors, and **thept01** for the [Vagrus Interactive Map](https://github.com/thept01/vagrus-interactive-map).

Dux is released under the [GNU General Public License, version 3](https://github.com/buronix/vagrus-dux/blob/main/LICENSE). See the [third-party notices](https://github.com/buronix/vagrus-dux/blob/main/THIRD-PARTY-NOTICES.md) for dependency licenses and the [GitHub repository](https://github.com/buronix/vagrus-dux) for the project.

**AI disclosure.** OpenAI Codex generated the C# implementation under buronix's direction. Buronix tested the mod in-game. ChatGPT generated the promotional artwork and drafted this listing.
