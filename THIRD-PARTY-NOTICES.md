# Third-party notices

Vagrus Dux is licensed under the [GNU General Public License, version 3](LICENSE).
The release ZIP contains Dux files only.

| Component | Role | Upstream license |
| --- | --- | --- |
| [BepInEx](https://github.com/BepInEx/BepInEx) | Loads the Dux C# plugin in Unity IL2CPP. | [LGPL-2.1](https://github.com/BepInEx/BepInEx/blob/master/LICENSE) |
| [HarmonyX](https://github.com/BepInEx/HarmonyX) | Provides the Harmony patching API through `0Harmony.dll` in the BepInEx installation. | [MIT](https://github.com/BepInEx/HarmonyX/blob/master/LICENSE) and [Harmony notices](https://github.com/BepInEx/HarmonyX/blob/master/LICENSE.Harmony) |
| [Il2CppInterop](https://github.com/BepInEx/Il2CppInterop) | Connects the plugin to the game's IL2CPP objects. BepInEx generates the game and Unity interop assemblies locally. | [LGPL-3.0](https://github.com/BepInEx/Il2CppInterop/blob/master/LICENSE) |

[Vagrus Mod Framework](https://www.nexusmods.com/vagrustherivenrealms/mods/4)
by **Krugmods** supplies the BepInEx setup for the supported installation.
Dux calls BepInEx, HarmonyX and the game's C# interop directly. The Lua API is
unused by the C# plugin. Install the framework from its own page. Its author requires permission
for redistribution, and the Dux ZIP contains no framework files.

[Vagrus Mod Configuration Menu](https://www.nexusmods.com/vagrustherivenrealms/mods/5)
by **Krugmods** provides the in-game Safe Passage checkbox. Dux ships its own
menu manifest and Lua registration file. Install the configuration menu separately.

[The community map by thept01](https://github.com/thept01/vagrus-interactive-map)
was used as a reference. Dux reads route data from the running game.
