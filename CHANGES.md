# What this version adds

This is jordan01236's version of [Mattizzle360/eft-flea-overlay](https://github.com/Mattizzle360/eft-flea-overlay). Everything below was added on top of the original. Each row lists its commits and the files to look at, so parts can be taken over one by one.

Rows marked **PR** are also in [pull request #1](https://github.com/Mattizzle360/eft-flea-overlay/pull/1); the others are only here.

## Prices and basics

| Change | Commits | Main files | |
|---|---|---|---|
| Prices compared after the Flea fee, scanning only while Tarkov is in front, unclear item names rejected | 9ed71ce | `ItemMatcher.cs`, `OverlayWindow.cs`, `TarkovApiService.cs` | PR |
| .NET 10, one exe that needs no .NET installed; minimize button, price checker switch, map drag and zoom | ad454d4 | `TarkovOverlay.csproj`, `build.ps1`, `MapWindow.cs` | PR |
| Memory given back after loading | 62a4aca | `MemoryTrim.cs` | PR |
| Works without crashing when Windows has no text recognition | 5d81033 | `HoverOcrScanner.cs` | |
| Cleaner look, drawn button signs, faster lists and map, several small fixes | a04e4c8, ca35454 | `GlyphText.cs`, `MapWindow.cs`, `MapImageService.cs`, `ScreenshotWatcher.cs`, `StateStore.cs` | |

## Map

| Change | Commits | Main files | |
|---|---|---|---|
| Drag the window by the whole top bar, resize it, zoom to yourself after a screenshot, tasks and bosses hidden at first, blue trail removed | 022d2ef, 2025b6e, f55fe70, 892a379, 9639cf0 | `MapWindow.cs` | PR |
| This raid's own extracts read from the screen, dotted line to the closest one | fc420f7 | `ExtractListReader.cs` | PR |
| Keys list: rooms, lock positions and quests | d57a1da | `MapDataService.cs`, `MapWindow.cs` | PR |
| Loot layer and legend, transits, what each extract needs, Labyrinth, Terminal and Icebreaker | bf1b7db, d8fb7aa | `ExtractRules.cs`, `MapDataService.cs` | |
| UN spawn places | aafa37c, f9af9b3, 3f34718 | `MapDataService.cs`, `MapWindow.cs` | |
| `MONEY` / `KEY` / `KEYCARD` beside extract names | f789a9e | `ExtractRules.cs` | |
| Green line to the closest extract that needs nothing, orange line to a closer one that does | c547c78 | `MapWindow.cs`, `ExtractRules.cs`, `MapWindow.Route.cs` | |
| Hostile extracts always recognised, `HOSTILE` / `NOT YOURS` beside names, lines name their extract, everything on The Lab in its right place, `Me` centers you from any zoom | ef9e63f | `ExtractListReader.cs`, `MapImageService.cs`, `MapWindow.cs` | |
| Floor buttons on nine maps, a screenshot shows your floor, other floors faint | 6ec8779 | `MapFloors.cs`, `MapWindow.Floors.cs`, `MapImageService.cs` | |
| Names of shops and buildings when zoomed in | 770aa93 | `MapNames.cs`, `MapWindow.Floors.cs` | |
| PvP season prices (euro flea market, trader prices until it opens), quests and maps; follows the character you play | 7052b3b | `TarkovApiService.cs`, `Models.cs`, `OverlayWindow.cs` | |
| Saved copy of tarkov.dev's data: faster start, works while the site is down | 7052b3b | `Http.cs`, `MapDataService.cs` | |
| In a raid only your own extracts are on the map | 7052b3b | `MapWindow.cs` | |
| Loot near you, Scav extracts on every map, unlock button | 9edda79 | `MapWindow.cs` | |

## Quests and items

| Change | Commits | Main files | |
|---|---|---|---|
| Quest progress from Tarkov's logs, for each character | bf1b7db | `QuestProgress.cs`, `TarkovLogWatcher.cs` | |
| Items tab: prices and which quests need an item; map buttons remembered | eba06bd | `MapWindow.Items.cs` | |
| Tabs on the bottom bar, quests without a map spot in the list | 007e7f4 | `MapWindow.cs`, `MapDataService.cs` | |
| One route past several quests to an extract | 6fdb554 | `RoutePlanner.cs`, `MapWindow.Route.cs` | |
| Each quest step listed once | f789a9e | `MapWindow.cs` | |
| Quest details with item pictures and have/need counts, trader names, faster search | 9edda79 | `MapWindow.Quest.cs` | |
| Tasks list for all maps | a4b4c86 | `MapWindow.cs` | |
| Optional quest steps hidden (button shows them), quests picked with + or ★ at the top, "Quest done" with undo | 330ace0 | `MapWindow.cs`, `MapWindow.Route.cs`, `MapDataService.cs` | |
| "This raid" shows only this raid's extracts and your active quests for this map or any map, with matching numbers | 3890f9d | `MapWindow.cs` | |
| The line to the closest extract stays next to one you picked; clicking a picked extract, task or key again unselects it | c0356ce | `MapWindow.cs` | |
| Quests of the maps you pick, in two groups: nothing needed, or a key or item to bring; the panel can be resized and stays open while you use the map | (this version) | `MapWindow.Panel.cs`, `MapWindow.cs`, `MapDataService.cs` | |
| No keys of its own (F7 to F10 removed) | 1a1b90e | `OverlayWindow.cs` | |
| Settings panel on the map instead of the tray menu; `Guns` switch: the price of an inspected gun with its mods appears by itself | 524fe0e | `MapWindow.Settings.cs`, `OverlayWindow.cs`, `ItemMatcher.cs` | |
| Tarkov's screenshot key can be changed under `Settings` (only with Tarkov closed, the old file is kept), a Getting started panel, the map opens on a plain double-click | bd291a1 | `ScreenshotKey.cs`, `MapWindow.Settings.cs`, `Program.cs` | |
| A key you pick under `Settings` shows and hides the map (none by default) | 0673672 | `ShowHideKey.cs`, `MapWindow.Settings.cs` | |

## Stash

| Change | Commits | Main files | |
|---|---|---|---|
| Stash tab read from your own screenshots: counts, value, found in raid, what quests need | 3868dd4, 0629c3e, 007e7f4, 9edda79, a4b4c86 | `StashReader.cs`, `StashStore.cs`, `MapWindow.Stash.cs` | |

## Good to know

- Most later parts build on earlier ones, and several commits hold more than one feature, so a plain cherry-pick can give conflicts in `MapWindow.cs`. The Stash, Items and quest details parts all need the quest progress part (bf1b7db).
- Like the original, it only uses screenshots you take, what is on the screen, and Tarkov's log files. It never presses keys or touches the game. The only thing it can change is Tarkov's screenshot key, when you ask for it and the game is closed.
- What extracts need is typed in from the Escape from Tarkov Wiki (26 December 2026), so a game patch can make it outdated.
- The stash reader was tested on real 2560x1440 screenshots; other sizes only on scaled ones.
