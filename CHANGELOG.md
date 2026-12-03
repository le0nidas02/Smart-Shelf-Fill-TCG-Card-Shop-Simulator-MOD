# Changelog

All notable changes to Smart Shelf Fill are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.1.0] - 2026-12-02

### Added
- **Restock At End Of Day** setting (off by default). When you end the day, Restock all runs by itself: all sales slots
  first, then all storage slots, from the boxes lying around. The hint "End of day: restocking N slots..." appears; F7
  cancels the pass. The pass is skipped while you are moving a shelf or a box (the reason is logged).
- Public source repository with documentation, contribution guide and continuous integration.

### Changed
- Log messages, error reports and code documentation are now in English.

### Fixed
- Restock all (and sometimes the fill key) only used a few boxes when many closed boxes were lying around, for example
  boxes stacked by a pallet delivery mod. The game releases its open/close lock for only one box every 0.85 seconds for the
  whole shop, so closed boxes stayed locked for minutes. The mod now releases the lock of a closed box before opening it.

### Notes
- The game saves when the day report opens, i.e. before the automatic restock. The restock is saved with the next regular
  save (opening the pause menu, returning to the main menu, or the next end of day). The mod deliberately never saves by itself.

## [1.0.0] - 2026-12-01

First public release on Nexus Mods. Contains everything from 0.5.0, plus:

### Changed
- "Debug Logging" is off by default.
- Shorter hints that fit into one line of the game's popup (about 58 characters), for example
  "No full box of X found (2 not full, 1 used by a worker)." or "Restocked 364 items and 60 boxes. 20 slots had no boxes."
  Long product names are cut at a word boundary.
- Licensed under MIT.

### Fixed
- Two hints could overlap ("Restock all: filling..." and the result). A new hint now replaces the mod's previous visible hint.

## [0.5.0] - 2026-12-01

### Added
- **Restock all (F7):** fills all sales slots first, then all storage slots, from boxes lying around. Emptiest slots first,
  one slot per frame (no stutter); pressing F7 again cancels; a summary appears in the game and in the log.
- Settings page in the F1 menu (Configuration Manager) and in the QOL ShopOS tablet ("Mod Config"): readable names,
  English descriptions, sections General, Sources and Troubleshooting. Changes apply immediately and are logged.
- **Enabled** setting to turn the mod off without uninstalling it.
- Clear hints in the game's popup that say why nothing happened, with product names as the game shows them.

### Changed
- The fill key does nothing while the F1 menu is open.
- Sales slots have their own numbers in the log.
- Config section `Debug` renamed to `Troubleshooting`. `UseWarehouseBoxes` is hidden until storage boxes become a source.

### Fixed
- Full boxes lying around **open** are now stored too (the game closes them itself). Previously the game's misleading text
  "Box has no item in it" appeared until the box was closed by hand.

## [0.4.1] - 2026-12-01

### Fixed
- The fill key did nothing ("no player found"): the field `InteractionPlayerController.m_Instance` is never set by the game.
  The player is now found through the game's singleton (only if it already exists) or a scene search.

## [0.4.0] - 2026-12-01

Same in-game behaviour as 0.3.1, rebuilt for reliability.

### Added
- Logic separated from the game (`SmartShelfFill.Core`) and covered by automated tests (`SmartShelfFill.Tests`), including a
  stress test with thousands of random situations and deliberately broken game behaviour, and memory tests.
- Start-up self-test of every game member the mod uses; after a game update the mod switches itself off with a clear message.
- Own log file `BepInEx\SmartShelfFill\SmartShelfFill.log` (limited to 2 x 1 MB) with readable error reports.
- Crash detection: if the game crashes during a run, the mod reports it on the next start.
- `test.cmd`; `build.cmd` only builds when all tests pass.

### Changed
- Private game fields are read through verified Harmony field references.
- Setting `MaxRayDistance` removed (no own raycast needed any more).

## [0.3.1] - 2026-12-01

### Fixed
- After Alt-Tab the fill key did nothing. The guard now checks the game's own mode flags instead of the mouse cursor.

## [0.3.0] - 2026-12-01

### Added
- Fill key on a sales slot: fills the slot with its labelled product from loose boxes until it is full, like a worker does.
- Fill key on a storage slot: stores matching full loose boxes until the slot is full.
- Empty boxes go into an empty box storage (big boxes) or the trash bin (setting `EmptyBoxHandling`).
- Boxes used by workers or held by the player are never touched.
- Protection against endless loops: every step is checked; on failure the action stops immediately. Hard limits per key press.

## [0.2.1] - 2026-12-01

### Fixed
- The version check failed because Enhanced Prefab Loader patches `Assembly-CSharp` while loading; it now hashes the file on disk.

## [0.2.0] - 2026-12-01

### Added
- Settings, version and hash check at start-up, diagnostic output for the targeted slot, ZIP package for mod managers.

## [0.1.0] - 2026-11-30

### Added
- Project skeleton.
