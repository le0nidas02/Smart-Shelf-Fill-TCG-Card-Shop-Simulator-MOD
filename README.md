# Smart Shelf Fill

[![CI](https://github.com/le0nidas02/Smart-Shelf-Fill-TCG-Card-Shop-Simulator-MOD/actions/workflows/ci.yml/badge.svg)](https://github.com/le0nidas02/Smart-Shelf-Fill-TCG-Card-Shop-Simulator-MOD/actions/workflows/ci.yml)

A BepInEx mod for **TCG Card Shop Simulator** that stocks shelves from the delivery boxes lying around your shop.
One key fills the slot you are looking at; another key restocks the whole shop.

![Smart Shelf Fill](media/nexus/01-title.jpg)

- **Download:** [Nexus Mods](https://www.nexusmods.com/tcgcardshopsimulator/mods/2192)
- **Game version:** 1.07 &middot; **Mod loader:** BepInEx 5 &middot; **License:** MIT

## Features

| Feature | Default key | What it does |
|---|---|---|
| Fill a sales slot | F6 | Look at a labelled sales slot with empty hands. The slot is filled with its product from boxes lying around (floor, delivery spot, outside) until it is full. Boxes that become empty are disposed of. |
| Store boxes | F6 | Look at a storage shelf slot. Matching full boxes (open or closed) are stored in that slot until it is full. |
| Restock all | F7 | Fills every sales slot first, then every storage slot. The emptiest slots get stock first. Runs over a few seconds without freezing the game; press F7 again to stop. |
| Restock at end of day | (setting) | Optional: runs Restock all automatically when you end the day. |

The mod works as if you were holding the right box and clicking the slot: it uses the game's own stocking methods,
so items fly onto the shelf exactly as when your workers stock it.

**Design goals**

- **Tells you why.** If nothing happens, the game's hint line explains it, for example
  "No full box of Booster Box found (2 not full, 1 used by a worker)."
- **Safe by design.** Every step is checked. If the game refuses something, the mod stops instead of retrying.
- **Leaves workers alone.** Boxes a worker is carrying or walking to are never touched.
- **Works with modded shelves and products.** Shelves from Furniture Overhaul and products from content mods are supported.
- **No game code patched.** No Harmony patches; the mod only reads game state and calls the game's own methods.
- **Update-safe.** A self-test runs at start-up. If a game update changes something the mod needs, the affected feature
  (or the whole mod) switches itself off with a clear log message.

![Before and after](media/nexus/02-before-after.jpg)

## Requirements

- TCG Card Shop Simulator 1.07
- [BepInEx Pack for TCG Card Shop Simulator](https://www.nexusmods.com/tcgcardshopsimulator/mods/8) (BepInEx 5)
- Optional: BepInEx Configuration Manager (F1 menu) or QOL ShopOS (tablet) to change settings in game

## Installation

1. Install BepInEx 5 for the game.
2. Install the mod with a mod manager (Vortex or similar) **or** unzip the release ZIP into the game folder, so that the DLL ends up in
   `TCG Card Shop Simulator\BepInEx\plugins\SmartShelfFill\LeonP.tcgshop.SmartShelfFill.dll`.
3. Start the game.

To uninstall, delete the `SmartShelfFill` folder. The settings file is `BepInEx\config\leonp.tcgshop.smartshelffill.cfg`.

## Usage

1. Have empty hands (no box or item in your hands, no menu open).
2. Look at a shelf slot and press **F6**, or press **F7** to restock everything.
3. A sales slot needs a product label. Slots without one are skipped on purpose: put the first item in by hand and the
   mod does the rest. The same applies to empty storage slots: store the first box by hand.

![Restock all](media/nexus/03-restock-all.jpg)

## Settings

Change them in the F1 menu (Configuration Manager), in the ShopOS tablet ("Mod Config"), or in the config file.
Changes apply immediately.

| Setting | Default | Description |
|---|---|---|
| Enabled | on | Turns the mod on or off. |
| Fill Key | F6 | Fills the targeted slot. Key combinations are allowed. |
| Restock All Key | F7 | Restocks all slots. Press again to stop. |
| Restock At End Of Day | off | Runs Restock all when you end the day. |
| Empty Box Handling | Storage Then Trash | Big empty boxes into an empty box storage, the rest into the trash. Alternatives: Trash Only, Keep. |
| Use Loose Boxes | on | Use delivery boxes lying around. |
| Debug Logging (advanced) | off | Writes every step to the log. Turn it on when you report a problem. |

![Settings in the ShopOS tablet](media/nexus/04-settings-tablet.jpg)

## Compatibility

- Works with Furniture Overhaul shelves, the Upstairs and Basement mods, and products from content mods.
- Other stocking mods may use F6/F7 as well; change the keys in the settings if needed.
- Restock at end of day: the game saves when the day report opens, i.e. before the restock. The restock is saved with the
  next regular save (pause menu, main menu, or the next day).

## Troubleshooting

The mod writes its own log to `BepInEx\SmartShelfFill\SmartShelfFill.log`. It contains every action, the reason when
something was skipped, and full error reports. When you report a problem, turn on **Debug Logging**, reproduce the problem
and attach this file.

## Building from source

Requirements: Windows, the [.NET SDK 10](https://dotnet.microsoft.com/download) and the game with BepInEx installed
(the mod project references the game's and BepInEx's DLLs; they are not part of this repository).

```powershell
git clone https://github.com/le0nidas02/Smart-Shelf-Fill-TCG-Card-Shop-Simulator-MOD.git
cd Smart-Shelf-Fill-TCG-Card-Shop-Simulator-MOD
.\build.cmd          # runs all tests, then builds dist\SmartShelfFill-<version>.zip
.\test.cmd           # runs the tests only
```

If the game is not installed in the default Steam folder, pass its path:

```powershell
dotnet build SmartShelfFill\SmartShelfFill.csproj -c Release -p:GamePath="D:\Games\TCG Card Shop Simulator"
```

The tests (`SmartShelfFill.Tests`) do not need the game and run on any platform with the .NET SDK.

## Repository layout

| Path | Contents |
|---|---|
| `SmartShelfFill.Core/` | Pure logic without Unity or game references (rules, actions, messages, settings, diagnostics). |
| `SmartShelfFill/` | The BepInEx plugin: entry point, runners and thin adapters to the game (`Game/`). |
| `SmartShelfFill.Tests/` | xUnit tests with fakes that behave like the verified game methods. |
| `docs/SPEC.md` | Specification with requirement IDs used in code and tests. |
| `docs/ARCHITECTURE.md` | Architecture, data flow and design decisions. |
| `docs/FEATURE-GUIDE.md` | How to add a feature, step by step. |
| `docs/GAME-API.md` | The game members the mod uses and their verified behaviour. |
| `tools/` | `dnmeta.py` (metadata dump) and `ildump.py` (IL reader) used to study the game. |

## Contributing

Contributions are welcome. Please read [CONTRIBUTING.md](CONTRIBUTING.md) first.

## Credits

Made by Dementedshatter. Written from scratch; no code was taken from other mods.
The code, tests and documentation were written with Claude (Anthropic) as a coding assistant; design, decisions and
in-game testing by the author.

Thanks to OPNeon Games for the game and to the BepInEx team for the mod loader.

## License

[MIT](LICENSE). You may reuse, modify and redistribute the code as long as the copyright notice and the license text are kept.
