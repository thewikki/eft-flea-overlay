# EFT Dynamic Island Price & Spawn Map Overlay

> **This is jordan01236's version** of [Mattizzle360/eft-flea-overlay](https://github.com/Mattizzle360/eft-flea-overlay). [CHANGES.md](CHANGES.md) lists what was added, with the commits for each part.

A lightweight, **100% external** Apple Dynamic Island–styled Windows companion overlay for **Escape from Tarkov** with two seamless features:

1. **Dynamic Island Cursor Price Tooltip:** Hover over any sellable item (Flea Market or Trader) to see the live **most recent lowest Flea price** (with live `$` / `€` equivalents) vs the **highest offer across all 9 traders**, highlighted in **Apple Yellow** for items averaging **≥ 20,000 ₽ per 1×1 slot**.
2. **2nd-Monitor Frameless Photo-Realistic Raid Map + Dynamic Island Notch:** Full-bleed rounded photo-realistic Tarkov terrain (adaptive aspect ratio per map) paired with a floating jet-black **Dynamic Island Notch** (`#F8000000`, `22px` corners, glowing status dot, clickable map picker, inline `Locked`/`Auto` chip, nearest PMC threat, and facing/coords), symmetrical corner pills (`↑N | Prices | Guns | Settings` and `Tasks | Boss | Mines | UN | Keys | Loot | – | ×`), and a slim **Bottom Dynamic Island Dock** with the tabs `Extracts | Tasks | Keys | Loot | Items | Stash`: click a tab or the arrow on the right to open its list. Passively detects the map you queued into from Tarkov's read-only `Logs` folder and locks your raid map so moving mid-raid **never jumps maps**, while drawing **highlighted Quest Item (`★` gold) & Task (`◆` purple) buildings**, **Boss spawn zones**, and **Minefield/Sniper borders**. Cursor price tooltips stay strictly on your primary monitor.

> **Windows 11 PrintScreen Tip:** Windows 11 intercepts `PrintScreen` by default to open Snipping Tool before Tarkov sees it. Either:
> - **Option A (Easiest):** With Tarkov closed, open `Settings` on the map and click `Change` beside **Screenshot key**. Or in Tarkov, go to `Settings -> Controls -> Take screenshot` and rebind it to **`F12`** or **`Insert`**, OR
> - **Option B:** In Windows 11, go to `Settings -> Accessibility -> Keyboard` and turn **OFF** *"Use the Print screen key to open screen capture"*.

> **100% External / Zero Game Attachment:** Never attaches to Escape from Tarkov, never opens its process, never reads memory, and never hooks DirectX. The one thing it can change is the screenshot key in Tarkov's settings file (`Control.ini`), only when you click `Change` for it and only while Tarkov is closed; the file as it was is kept beside it. Set Tarkov Display Mode to **Borderless**.

> **Use at your own risk:** external does not mean approved. Battlestate Games has not said that OCR or map-position tools are allowed.

## Download

Get `TarkovOverlay.exe` from the [latest release](https://github.com/jordan01236/eft-flea-overlay/releases/latest), put it in any folder and double-click it. Nothing to install (64-bit Windows 10 2004 or newer, or Windows 11). A short *Getting started* panel opens the first time.

The exe is not signed, so Windows SmartScreen may warn about an unknown publisher: `More info` > `Run anyway`. If you would rather not, build it yourself.

## Build

Install the .NET 10 SDK, then run `build.ps1` to produce `TarkovOverlay.exe`. The exe runs on PCs without .NET. The map opens when it starts; with `--tray` it starts with only the icon beside the clock.

## Quick Start

1. Set Escape from Tarkov to **Borderless** (`Settings -> Graphics -> Screen Mode`).
2. Double-click `TarkovOverlay.exe`. With Tarkov closed, click `Change` beside **Screenshot key** (in *Getting started* or `Settings`) and press the key you want, such as `F11`.
3. **Price Check (off by default):** Click `Prices` in the top left of the map (the dot turns green), then hover any item in your stash or in-raid — the Dynamic Island capsule pops up above your cursor (refreshes live via HTTP ETag on every re-hover) and disappears automatically when you move off.
4. **Where Did I Spawn?:** Press your screenshot key in-raid — the Spawn & Extract Map pops up automatically on your **2nd monitor** showing where you are, which way you're facing, nearby PMC spawns, and clickable extract routes.

## How prices and scanning work

- Prices, quests and maps follow the character you play (PvP, PvP season or PvE), as Tarkov's logs tell it; `Settings` on the map changes it by hand. The season flea market only takes euros, so its prices are shown in euros and converted to roubles with the rate for buying euros. Until players can sell there, trader prices are used.
- What tarkov.dev sends is also kept in `%APPDATA%\TarkovFleaOverlay` (about 4 MB per character type, and up to 250 MB for all map pictures). It is only downloaded again when it changed, and if tarkov.dev is down the overlay works with the saved copy and says from when it is. A map picture is saved the first time you open that map.
- Flea and trader are compared **after the Flea listing fee** (base rate, without hideout or skill discounts). The tooltip shows the after-fee amount and how long ago tarkov.dev last saw the price.
- The area around the cursor (860x220 px) is read only while Tarkov is the active window. It is held in memory and never saved, except with `Debug picture in 3 s` under Settings (`%APPDATA%\TarkovFleaOverlay`).

## Map layers

`★ Tasks`, `Boss`, `UN`, `Keys` and `Loot` are hidden at first; click them to show or hide them. The overlay remembers which ones were on (Settings: `Remember map buttons`). (`Keys` and `Loot` need a window at least about 915 wide, or use the drawer). After a raid screenshot, possible PMC spawns 35-180 m away turn orange and the title shows the nearest one. These are fixed spawn points, not live players.

Labyrinth, Terminal and Icebreaker are included. tarkov.dev has no extracts or containers for Terminal yet, and no containers for Icebreaker. The first time a map opens, its picture is downloaded, which takes a few seconds.

## Tasks and quest progress

The overlay reads started, finished and failed quests from Tarkov's own log files, so finished quests drop out of `To do` and active ones come first. Only quests in the logs still on your PC are known; when a quest is active, the ones it needs count as finished. PvP, PvE and PvP season characters are kept apart, and the character you played last is used. Click `○` beside a task to change it by hand (`○` open, `◐` active, `✓` finished). `Reset` (click twice) forgets the progress and marked items of this character. A new quest that tarkov.dev does not list yet cannot be shown.

Quests without an exact spot, such as "eliminate Scavs on Customs", are in the list of their map as `ANYWHERE ON THIS MAP`; quests that use an extract point to that extract. Active quests that work on every map are at the bottom under `ON ANY MAP`.

A quest that can be done at any of several places is one line in the list, for example `2 POSSIBLE PLACES`; the map still shows each place, and a route uses the one that suits it best. Quests that exist once for BEAR and once for USEC show your side's version as soon as one of them is started or finished.

The line of maps under the search box chooses whose quests are listed: `Current map` follows the map that is open, `All maps` lists everything, and `No map` has the quests that are not tied to a map. Click several maps to list them together. A raid switches to `Current map` by itself until you pick something else, and your own choice comes back after it.

Unless you list all maps, each map's quests are in two groups: `NOTHING NEEDED` (open rooms, items lying around, kills) and `BRING A KEY OR ITEM` (keys, markers, items to leave there, certain weapons or gear). What a step needs is also on its line. This goes by step, so one quest can be in both groups, and it only knows what tarkov.dev lists.

The panel stays open while you move and zoom the map or pick something in it; close it with the arrow. Drag its top edge or the small bar to make it higher, and its left or right edge to make it narrower. Double-click an edge for the automatic size. Outside a raid, clicking a quest of another map opens that map.

`Details` on a quest opens everything it needs: the steps, and each item with its picture, how many you have of how many (`1/2`), whether it must be found in raid, and what your stash screenshots show. The number on the `Tasks` tab is the number of quest lines with the chosen filter.

### One route for several quests

Click `+` beside every quest you want to do in this raid. The map shows the shortest order from where you are (after a raid screenshot) past all of them to an extract, with numbered stops. The extract is the best one for the route; click another one on the map or under `Extracts` to end there instead. A quest that wants you to use a certain extract is always the last stop. `Done` goes on to the next stop, and finished quests leave the route by themselves. Distances are straight lines: walls, fences and minefields are not taken into account.

## Items

Open the drawer and choose `Items` to search any item: its lowest Flea price, the best trader, and every quest that needs it. Finished quests stay in the list crossed out; `Finished quests: shown` hides them. You can search a quest's name too. With an empty search box the list shows all quests that need items, active ones first.

Tick the box when you have the items, or use `−` and `+` for part of them. This works for quests you have not started. Marks are kept for each character, and the price popup says `Keep 3 for Shortage` until you have them. `Items 1/3` in the `Tasks` list opens that quest's details. "Sell any items" objectives are left out, because they accept thousands of items.

## Floors

Customs, Factory, Ground Zero, Icebreaker, Interchange, The Lab, Reserve, Shoreline and Streets have floor buttons left of the zoom buttons. A raid screenshot shows the floor you are on, marked with a dot; click another one to look at it. Picking a key, task or extract from a list shows its floor. What lies on another floor is faint: `▲` is above the floor you look at, `▼` below it, and loot there is drawn as small triangles. Boss and UN marks have no height, so they stay the same on every floor. A floor's picture is downloaded the first time you open it.

## Names

Zoom in to see the names of shops and buildings in small text: areas first, then single shops. Only names on the floor you look at are shown, and a name that would cover another one waits until you zoom in further. `Abc` under the zoom buttons turns them off. The names come from tarkov.dev; Labyrinth, Terminal and Icebreaker have none.

## UN spawns

`UN` marks where UN soldiers can appear in a PvP season raid: squares are soldiers, triangles the response team, crosses snipers and shields security. Places of the same kind within 50 m of each other share one mark. These are fixed places from tarkov.dev, not where they are in your raid, and it gives no chances for them. On Ground Zero they are for level 21+ only. UN supply caches are not in the data.

## Loot

`Loot` marks where containers can be. Open the drawer and choose `Loot` to pick the kinds: safes, weapon boxes, caches, PC blocks and so on. These are fixed places from tarkov.dev, not what is inside them, and most are missing in any one raid: on Interchange a cache was there roughly 1 time in 10 and a bag or box about 1 in 3, by older data. While loot or UN spawns are shown, a legend at the top left explains the marks; click `Legend` to fold it away or bring it back.

`Near me` is on by default: after a raid screenshot, all kinds of loot are shown in the part of the map you are zoomed in on, even while loot is off for the whole map. Turn it off in the `Loot` tab.

## This raid's extracts

Scav extracts are on the map too, marked `SCAV`. Once this raid's extract list was read, only the extracts on it are shown; choose `PMC`, `Scav` or `All` under `Extracts` to see the others, faded and marked `NOT YOURS`. The closest extract and routes leave them out. `Scav on map` hides the Scav ones.

When the countdown before a raid starts, the overlay looks at the right side of the game screen about once a second, for up to 50 seconds, until it has read Tarkov's extract list. It works with the price checker off. The map then shows only those extracts (`This raid`; `PMC`, `Scav` and `All` bring the others back). If the list was missed, press `O` in game to show it and take a Tarkov screenshot while it is visible. Matching uses English names. Extracts that Tarkov lists in red (such as "Hostile to UN Force") are red and marked `HOSTILE`. Before the list was read, UN extracts are marked `HOSTILE?`, because only the list tells. This is what the list said when it was read; if it changes during the raid, press `O` and take a screenshot again.

On the map, `MONEY`, `KEY`, `KEYCARD` or `GPS` beside an extract's name tells you to bring that. `INTELLECT 7` means your character needs that skill level. Under each extract is what it needs: a key, a flare, money, a switch, no backpack. These notes come from the Escape from Tarkov wiki and can be out of date after a patch. Pick an extract to see its switches (blue `⚡`). Orange diamonds are transits to other maps.

After a raid screenshot, a dotted green line leads from you to the closest extract that needs nothing: no key, money, partner, flare, switch or waiting. When one that does need something is closer, a dotted orange line leads there too. Each line says which extract it leads to and how far that is. Hostile extracts are left out; a UN checkpoint counts as free only after this raid's extract list was read. A route also ends at an extract that needs nothing. Pick another extract or a task for a route to that one.

A map locks when a raid starts and unlocks when it ends. If it is still locked in the main menu, open the map list and click `I'm in the main menu: unlock`. Picking a map in the menu is only a preview.

## Keys

Open the drawer at the bottom of the map and choose `Keys` for every key used on that map: the room or building it opens, how far away it is after a raid screenshot, and the quests that use it. `Quest` means the quest needs the door it opens; `Find or hand in` means it wants the key itself. Finished quests are left out. Click a key to zoom to its door, and the `×` above the tabs to clear it. The `Keys` button at the top right marks all locks on the map (purple = quest key).

## Stash

Take a Tarkov screenshot of your character screen (`GEAR`) outside a raid. The overlay reads the stash on the right (not what you wear or carry) and lists it under `Stash` in the drawer: how many you have, what it is worth, and which active quests want it. Scroll down and take another one until all rows are seen; the tab says which rows are missing. Every item is kept at its own row, so overlapping screenshots do not count twice, and a new screenshot replaces what was there.

- `✓ found in raid` and `not found in raid` are counted separately. Quests that need found-in-raid items only get checked ones; other quests use unchecked items first. The mark is yellow when a quest you have now wants the item.
- The boxes in `Items` fill in from your stash. One item is never used for two quests, and active quests go first.
- An item that is cut off at the bottom edge is recognised by its name and picture; its checkmark is filled in by the next picture that shows it, or you answer it in the list.
- `Delete all` (click twice) empties the list and moves the stash screenshots it was read from to the Recycle Bin, so you can start over after reorganizing.
- An open container, such as a Scav Junk box, gets its own list. Close it for a picture of the stash behind it.
- When two items share a short name, their pictures are compared with the ones from tarkov.dev. If it is still not certain, the tab asks.
- The value is an estimate: guns without your changes, and used items as if they were full. Items cut off at the edge of the picture are skipped.
- `End` as screenshot key also scrolls the stash to the bottom, so use another key such as `F12`.
- 1440p and 4K are read best. At 1080p a few items can be missed.

Only the screenshot is used for this, not Tarkov's memory or network.

Keep your mouse outside the stash when you take the picture: the name that Tarkov shows under it hides other items. The item under the mouse is still counted by that name, and squares that could not be read are listed until you take that part again.

## Screenshots

With `Delete raid screenshots` on (under Settings), new raid screenshots (the ones with coordinates in their name) are deleted after they are read. Screenshots taken in the menus, files that were there before, and all other files are left alone.

## Controls

The overlay has no keys of its own unless you pick one, so none can get in the way of the game. `Settings` > `Show / hide key` sets a key, such as `F11`, that shows and hides the map from inside the game; other programs do not get that key while the overlay runs. Tarkov's own screenshot key can be changed under `Settings` > `Screenshot key`.

| Control | Action |
|---|---|
| **Your screenshot key** | Drop live directional spawn pin & pop up Spawn/Extract Map on **Monitor 2** |
| **Mouse wheel** or **`+` / `−`** | Zoom the map, up to 8x. The number between them returns to the whole map |
| **Drag the map** | Move around while zoomed in. Drag the title in the top middle to move the window |
| **`Me`** | Zoom to your last position, from any zoom level. This also happens by itself after each raid screenshot. Grey while your position is not known |
| **Drag an edge or corner** | Resize the map window; the size is remembered. Double-click an edge for automatic size |
| **`–`** | Minimize to the taskbar. A new screenshot or the taskbar brings it back |

Everything else is under **`Settings`** in the top left of the map: item prices, gun prices, from which price a popup turns yellow, popup opacity, PvP / Season / PvE, deleting raid screenshots, refreshing prices and quitting.

**Gun prices** (`Guns` in the top left, off by default): open a gun's Inspect window in Tarkov and hold the mouse still over it for a moment. The popup adds up Mechanic's price for the gun and every mod it can read. While this is on and the mouse rests, an area of up to 1400x920 px around it is read; it is never saved.

The gold **`₽`** icon beside the clock only shows or hides the map (double-click) and closes the overlay.
