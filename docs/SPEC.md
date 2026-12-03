# Smart Shelf Fill: Specification

Game version: TCG Card Shop Simulator 1.07. Mod version: 1.1.0.

This document defines what the mod does. Each requirement has an ID that the code and the tests refer to
(for example `SPEC S14` in a comment, or the test `WT4_PartlyUsedBoxes_AreNotStored_AndTheMessageSaysWhy`).

Status values:

- **Implemented**: in the current release and covered by tests where possible.
- **Planned**: agreed, not implemented yet.

---

## 1. Summary

**Guiding principle:** pressing the fill key with **empty hands** does exactly what would happen if you held the right
box from the floor and clicked the slot you are looking at, without fetching the box first.

The mod has four features:

| Feature | Trigger | What it does |
|---|---|---|
| 1. Fill a sales slot | Fill key (default F6) on a sales shelf slot | Puts items of the slot's labelled product onto the shelf from delivery boxes lying around, until the slot is full. Empty boxes are disposed of. |
| 2. Store boxes | Fill key on a storage shelf slot | Puts matching full delivery boxes into that storage slot until it is full. |
| 3. Restock all | Restock key (default F7) | Runs feature 1 for every sales slot, then feature 2 for every storage slot. |
| 4. Restock at end of day | Ending the day (optional setting) | Runs Restock all automatically when the day report opens. |

All game changes go through the game's own methods (`InteractablePackagingBox_Item.DispenseItem` and friends).
The mod uses no Harmony patches.

---

## 2. Feature 1: fill a sales slot

| ID | Topic | Requirement | Status |
|---|---|---|---|
| S1 | Trigger | Configurable key, default **F6**; key combinations are allowed. | Implemented |
| S2 | Target | Exactly **one slot** (`ShelfCompartment`) that the player is looking at, not the whole shelf. | Implemented |
| S3 | Shelves | Item sales shelves (`Shelf`) and the item slots of card/item combi shelves. Storage shelves (`WarehouseShelf`) use feature 2. **Never** card display cases (`CardShelf`) or card storage. | Implemented |
| S4 | Product | The slot's **label** (`ShelfCompartment.m_ItemType`). It stays when the slot is empty. | Implemented |
| S5 | Unlabelled slots | Slots **without a label are always skipped**, with a hint. There is no setting for this. | Implemented |
| S7 | Box sources | Loose boxes (floor, delivery spot, outside). Boxes from storage shelves as a second source are milestone M5. | Loose boxes: Implemented. Storage: Planned |
| S8 | Box order | Partly used / smallest boxes first (no half-empty boxes left lying around), then the box nearest to the player. | Implemented |
| S9 | Amount | **Until the slot is full**, using several boxes one after another if needed. | Implemented |
| S10 | Empty boxes | Disposed of like a worker does: **big** boxes into an empty box storage with free space (the game only accepts big boxes there), otherwise and all small boxes into the trash bin. Setting `EmptyBoxHandling` can also keep them. | Implemented |
| S11 | Feedback | Own English one-line message in the game's hint popup that says **why** nothing happened, e.g. "No full box of X found (2 not full, 1 used by a worker)." At most about 58 characters. A new hint replaces the mod's previous visible hint instead of opening a second line. Fallback: the game's built-in texts. Every action is also logged. | Implemented |
| S12 | When the key works | Only in normal walking mode: **not** with a box, item or card in the hands, with a menu, the phone, the ShopOS tablet or the F1 menu open, or while moving furniture. Never with `Enabled = false`. | Implemented |
| S13 | Presentation | Through `DispenseItem`, so it looks like normal stocking. | Implemented |
| S14 | Workers' boxes | Boxes a worker carries or is walking to are **never** touched; neither is the box in the player's hands. | Implemented |
| S16 | Locked boxes | The game locks a box on every open or close and releases the locks through one global queue, **one box every 0.85 s**. With many boxes in the queue (for example after a large delivery or a big Restock all), closed boxes stay locked for minutes and cannot be opened. Before opening a closed, locked box, the mod releases its lock with the game's own method (`ResetToggleOpenClose`). Open boxes are never touched. | Implemented |
| S15 | Partly used storage box | When milestone M5 takes a box from storage and the slot is full before the box is empty, the box goes back into its storage slot. | Planned |

---

## 3. Feature 2: store boxes in a storage slot

| ID | Topic | Requirement | Status |
|---|---|---|---|
| W1 | Goal | Put full delivery boxes into matching slots of **storage shelves** (`WarehouseShelf`). | Implemented |
| W2 | Trigger | **The same key, depending on context:** sales slot targeted, feature 1; storage slot targeted, feature 2 fills exactly that storage slot. | Implemented |
| W3 | Eligible boxes | Only **loose, full** boxes with the slot's product **and box size**, **open or closed** (the game closes open boxes itself when storing them). Partly used boxes stay where they are; the fill key on a sales slot uses them first (S8). Nearest box first. | Implemented |
| W4 | Slot without a product | **Skipped** with a hint, like S5. The first box of a new product is stored by hand; afterwards the key fills the rest. | Implemented |
| W5 | Box sizes | Big and small boxes never share a slot (game rule). A slot that already holds or receives boxes keeps its size; an empty slot takes the size of the nearest eligible box. | Implemented |
| W6 | No space | Boxes stay where they are; log and hint say why. | Implemented |
| W8 | Workers' and player's boxes | Never touched (as S14). | Implemented |
| W9 | Technique | The same game method as storing by hand or by a worker (`DispenseItem` on the storage compartment). | Implemented |

---

## 4. Feature 3: Restock all

| ID | Topic | Requirement | Status |
|---|---|---|---|
| A1 | Trigger | Separate key, default **F7** (free in the game and in common mods). Setting `General/RestockAllKey`. | Implemented |
| A2 | Scope | **All** sales slots with a label and free space (shelves and the item slots of combi shelves), **then all** storage slots with a product and free space. Never card display cases (S3). | Implemented |
| A3 | Order | The **emptiest slot first** (when stock is short, empty slots get something first); on a tie, the slot nearest to the player. | Implemented |
| A4 | Per slot | Exactly the same as the fill key on that slot (feature 1 or 2, including disposal, S14/W8, L1). For sales slots, the boxes nearest to the **slot** are used first. | Implemented |
| A5 | Pacing | **One slot with work per frame** (slots without work are cheaper, up to 25 per frame), so the game does not stall when many boxes are opened. A large shop takes a few seconds. | Implemented |
| A6 | Cancel | **Pressing the key again** cancels. So do `Enabled = false` and losing the player (save changed). While Restock all runs, the fill key does nothing. | Implemented |
| A7 | Safety | Every slot has the L1 protection. After **3 safety stops** the whole run stops. Errors produce an error report and end the run. A crash leaves a run marker. | Implemented |
| A8 | Feedback | Start: "Restock all: filling N slots... (press again to stop)". End, for example: "Restocked 148 items and 9 boxes. 3 slots had no boxes." Cancelled: "Restock stopped: 4 items and 0 boxes so far." The log has one line per slot with work and a summary with the duration. | Implemented |

---

## 5. Feature 4: Restock all at the end of the day

| ID | Topic | Requirement | Status |
|---|---|---|---|
| D1 | Switch | Setting `General/RestockAtEndOfDay` (bool), default **off**, so the mod never rearranges shelves without being asked. | Implemented |
| D2 | Trigger | The **day report** opens (`EndOfDayReportScreen.IsActive()` changes from false to true). This happens exactly when the player ends the day (key or confirm button). No Harmony patch: the mod polls the value every frame. The first observation after loading or enabling never triggers. | Implemented |
| D3 | Guard | Menus do not count (the day report is a menu itself). The automatic run is skipped (with a log line) only while the player is moving a shelf or a box. The box in the player's hands is never used. | Implemented |
| D4 | Behaviour | Exactly Restock all (A2-A7) with the same settings. If a pass is already running (F7), no second pass starts. F7 also cancels the automatic pass. | Implemented |
| D5 | Feedback | Start: "End of day: restocking N slots...", end as in A8. If everything is full, only a log line. | Implemented |
| D6 | Saving | The game saves **when the day report opens** (`EndOfDayReportScreen.OpenScreen` calls `ShelfManager.SaveInteractableObjectData` and `CGameManager.SaveGameData(0)`), i.e. **before** the restock. The mod does **not** save by itself. The restock is saved with the next regular save: opening the pause menu (shelves), returning to the main menu (everything), or the next end of day. Closing the game hard right after the report loses only the restock; the save stays consistent. | Implemented |

---

## 6. Safety requirements

These requirements come from analysing the bugs of an older auto-storage mod (only its metadata was inspected;
no code was taken). That mod kept trying to push boxes into an already full slot and did not work with shelves from
other mods, because it guessed product types from field names, found slots by object names, called methods by
name through reflection and corrected physics by itself.

| ID | Requirement | Prevents |
|---|---|---|
| L1 | **No endless loop:** after every game call, check that the step had an effect (exactly one item moved, or occupancy increased). If not, **stop immediately** and log the reason. Never retry. Hard limits per key press (capacity + 1 attempts for storage, 500 items for sales). One key press is one pass; nothing keeps running in the background. | Endless retries |
| L2 | **Shelves from other mods must work:** use only the real game classes (`ShelfCompartment`, `WarehouseShelf`, `Shelf`) and the game's manager lists. **No** object names, no hierarchy heuristics, no reflection search for "similar" fields. | Modded shelves ignored |
| L3 | **No physics tricks** (no freezing or moving rigidbodies). Storing only through the game method, so the rules of other mods still apply. | Follow-up errors |
| L4 | Compare products only by `EItemType` value (including values added by content mods), never by name. | Content-mod products |
| L5 | Every stopped action writes **one** clear log entry with the reason (for example "storage slot did not accept the box (occupancy 8 -> 8)"). | Diagnosis |

---

## 7. Non-goals

- No permanent automatic refilling (not a replacement for workers). Actions run on a key press or once at the end of the day.
- No buying or ordering.
- No own windows and no new assets. Settings use the existing menus (section 8); hints use the game's popup (S11).
- No cards (card display cases, card storage).
- No slots without a label (S5).

---

## 8. Settings

File: `BepInEx\config\leonp.tcgshop.smartshelffill.cfg`. The same settings appear in the F1 menu
(BepInEx Configuration Manager) and in the "Mod Config" app of the QOL ShopOS tablet. All settings are defined in one
place in the code: `SmartShelfFill.Core/Settings/SettingsCatalog.cs`. Changes apply immediately.

| Section | Key (display name) | Type | Default | Meaning |
|---|---|---|---|---|
| General | `Enabled` (Enabled) | bool | `true` | Turns the mod on or off without uninstalling it. |
| General | `FillKey` (Fill Key) | KeyboardShortcut | `F6` | Fill key (S1); combinations allowed. |
| General | `RestockAllKey` (Restock All Key) | KeyboardShortcut | `F7` | Restock all (A1); press again to cancel. |
| General | `RestockAtEndOfDay` (Restock At End Of Day) | bool | `false` | Run Restock all automatically when the day ends (D1). |
| General | `EmptyBoxHandling` (Empty Box Handling) | enum | `StorageThenTrash` | `StorageThenTrash`, `TrashOnly` or `Keep` (S10). |
| Sources | `UseLooseBoxes` (Use Loose Boxes) | bool | `true` | Use loose boxes (S7). When off, sales slots are not filled until M5 adds storage as a source. |
| Troubleshooting | `DebugLogging` (Debug Logging) | bool | `false` | Detailed log; shown under "Advanced settings" in the F1 menu. |

Rules:

- **Section names** are chosen so that both menus, which sort alphabetically, show "General" first.
- **Section and key** are the identity in the .cfg file and are never renamed after a release (R3).
- **Descriptions** are English and at most **150 characters** (the tablet cuts longer ones). A test enforces this.
- **Display names** are the key split into words ("FillKey" becomes "Fill Key"), exactly as the tablet does it.
- **No dead settings:** a setting is only added when it does something.

---

## 9. Acceptance tests

Automated tests live in `SmartShelfFill.Tests`. The IDs below are used in test names. In-game checks are marked "in game".

**Feature 1**

| ID | Situation | Expected |
|---|---|---|
| T1 | Labelled empty slot and a matching loose box | The slot is filled; the box loses exactly as many items. |
| T2 | Slot is full | Hint "already full", nothing else happens. |
| T3 | No matching box | Hint, nothing happens. |
| T4 | Slot without a label | Hint, nothing happens. |
| T5 | A box becomes empty | It goes into an empty box storage (if there is space), otherwise into the trash; with `Keep` it stays. |
| T6 | Box has fewer items than the slot needs | The next matching box is used until the slot is full. |
| T7 | Box or items in the hands | The key does nothing. |
| T8 | Save and reload (in game) | Amounts in slot and box are correct; no duplicates or losses. |
| T9 | A worker stocks at the same time | No "stolen" box, no errors in the log. |
| T11 | Menu open (F1, phone, ShopOS) | The key is ignored. |
| T12 | Slot on another floor (Upstairs/Basement mods, in game) | Works the same. |
| T15 | Sales shelves from Furniture Overhaul (in game) | Works like vanilla (L2). |
| T16 | Products from content mods (in game) | Recognised and stocked correctly (L4). |
| T17 | Settings page (in game) | The mod appears in the F1 menu and in the tablet as "Smart Shelf Fill"; changes apply immediately. |
| T18 | `Enabled = false` | The keys do nothing; the log records the change. |
| T19 | Closed boxes locked in the game's open/close queue (S16) | The lock is released and the boxes are used; open boxes are never released. |

**Feature 2**

| ID | Situation | Expected |
|---|---|---|
| WT1 | Storage slot for product X (small boxes), 3 full loose X boxes | Boxes are stored until the slot is full. |
| WT2 | Storage slot is full | Hint "already full", no attempt at all. |
| WT3 | Storage slot without a product | Hint, nothing happens (W4). |
| WT4 | Only partly used X boxes | Nothing stored; the hint says "not full". |
| WT5 | Big X boxes, slot for small boxes | Ignored; the hint says "wrong size". |
| WT6 | Store, save, reload (in game) | Boxes are in storage; no duplicates or losses. |
| WT7 | The slot becomes full while storing | Immediate stop, **no** further attempts (L1). |
| WT8 | Open but full box | Stored; the game closes it. |
| WT9 | No box | The hint names the product, shortened if it is long. |

**Feature 3**

| ID | Situation | Expected |
|---|---|---|
| AT1 | Sales slot and storage slot for the same product, 2 full boxes | Sales slot first (first box partly used), then only the second box into storage. |
| AT2 | Full, unlabelled and "other" slots | Left out; emptiest first, storage last. |
| AT3 | Short stock | The emptiest slot gets it. |
| AT4 | 3 slots with work | 3 frames, one each. |
| AT5 | 30 slots without boxes | Quick (up to 25 per frame); hint "Restock all: no boxes for 30 slots." |
| AT6 | The game refuses (per slot) | Stop after 3 safety stops; no retries. |
| AT7 | Key pressed again | Stops before the next slot. |
| AT8 | Everything full | "Restock all: nothing to do." |
| AT9 | Result | Player message and log summary are correct. |
| AT10 | Many boxes locked in the open/close queue (S16) | All slots are filled. |

**Feature 4**

| ID | Situation | Expected |
|---|---|---|
| DT1 | The report opens and stays open | Exactly one start. |
| DT2 | Next day, next end of day | One start again. |
| DT3 | First observation: report already open | No start. |
| DT4 | Mod disabled and enabled while the report is open | No start. |
| DT5 | Box in the hands / menu mode | Start allowed. |
| DT6 | A shelf or box is being moved | Skipped, reason in the log. |
| DT7 | No player | Skipped. |
| DT8 | End the day with boxes lying around (in game) | Hint "End of day: restocking...", shelves full, result in the log; after pause menu, main menu and reload the shelves are still full. |

---

## 10. Compatibility

- Tested together with: BepInEx Configuration Manager, Enhanced Prefab Loader, TextureReplacer, Enhanced Binder,
  Basement, Build, CardGrade Overhaul, Furniture Overhaul, Purchase Overhaul, QOL ShopOS, Upstairs,
  Collection Tracker, Upgrades, ResolutionPlus and content mods that add products.
- **Keys:** F6 and F7 are not used by the game. The game itself reads F1 (developer cheat menu), F5 and F9.
  Other stocking mods may use F6/F7/F8; both keys can be changed in the settings.
- **Furniture Overhaul** adds sales and storage shelves; they are real game shelves and work (L2, T15).
- **Content mods** add products as new `EItemType` values; they work (L4, T16).
- **Game updates:** at start-up the mod checks the game version and the SHA-256 of `Assembly-CSharp.dll`, then runs a
  self-test of every game member it uses. Missing members switch off the affected feature, or the whole mod, with a
  clear log message instead of failing during play.

---

## 11. Release and repository

| ID | Topic | Requirement | Status |
|---|---|---|---|
| R1 | Package | ZIP with `BepInEx/plugins/SmartShelfFill/<dll>` relative to the game folder. The same ZIP is used for mod managers and Nexus Mods. The build creates it in `dist/`. | Implemented |
| R2 | Development install | Through a mod manager (ZIP). Direct copy only with `-p:DeployToGame=true`. | Implemented |
| R3 | Identity | GUID `leonp.tcgshop.smartshelffill`, name "Smart Shelf Fill", DLL `LeonP.tcgshop.SmartShelfFill.dll`. Never changed after the first release, or users lose their settings. | Implemented |
| R4 | Language | Settings, player messages, logs, code comments and documentation in English. | Implemented |
| R5 | License | MIT. | Implemented |
| R6 | Dependencies | BepInEx 5 only. Other mods are supported but never required. | Implemented |
| R7 | Clean repository | No third-party code, no game DLLs or assets in the repository or the package. Metadata dumps stay local. | Implemented |
| R8 | Release standards | `DebugLogging` off by default; Semantic Versioning; `CHANGELOG.md`; version and hash warning. | Implemented |
| R9 | Public repository | Private and machine-specific files are excluded by `.gitignore`; `.githooks/pre-commit` and CI check every commit for private data and emojis. | Implemented |
