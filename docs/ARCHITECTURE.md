# Architecture

This document explains how Smart Shelf Fill is built and why. For *what* the mod does, see [SPEC.md](SPEC.md);
for the game members it uses, see [GAME-API.md](GAME-API.md); for adding a feature, see [FEATURE-GUIDE.md](FEATURE-GUIDE.md).

## 1. Overview

The solution has three projects:

| Project | Target | Purpose |
|---|---|---|
| `SmartShelfFill.Core` | netstandard2.1 | All decisions: which boxes, which slots, in which order, when to stop, what to tell the player. No Unity or game references. |
| `SmartShelfFill` | netstandard2.1 | The BepInEx plugin. Wires the core to the game through thin adapters. Compiles the core **as source**, so users install a single DLL. |
| `SmartShelfFill.Tests` | net10.0 | xUnit tests for the core, using fakes that behave like the verified game methods. |

```
                    +---------------------------------------------+
 BepInEx  --------> | Plugin (MonoBehaviour)                      |
                    |   Awake: settings, log, version check,      |
                    |          self-test                          |
                    |   Update: keys, Restock all step, day end   |
                    +------+--------------------+-----------------+
                           |                    |
                    +------v------+      +------v-----------+
                    | F6Runner    |      | RestockAllRunner |   runners: guard, logging,
                    +------+------+      +------+-----------+   error reports, hints
                           |                    |
          +----------------v--------------------v----------------+
          | SmartShelfFill.Core                                  |
          |   Rules:   PlayerGuard, BoxSelection, EmptyBoxDisposal,|
          |            DayEndTrigger                              |
          |   Actions: ShelfAction -> SalesSlotFiller /           |
          |            WarehouseSlotFiller, RestockAllPlan/Run    |
          |   Text, Settings, Diagnostics                         |
          |   Ports:   IShelfSlot, IDeliveryBox, IEmptyBoxBin     |
          +----------------+-------------------------------------+
                           | implemented by
          +----------------v-------------------------------------+
          | SmartShelfFill/Game (adapters, forwarding only)      |
          |   GameSlot, GameBox, GameEmptyBoxBin, GameWorld,      |
          |   GameHints, GameFields, GameApiRequirements          |
          +----------------+-------------------------------------+
                           |
                    Assembly-CSharp (the game)
```

## 2. Runtime flow

### Start-up (`Plugin.Awake`)

1. Bind all settings from `SettingsCatalog` (they appear in the F1 menu and the ShopOS tablet automatically).
2. Open the mod's own log file `BepInEx/SmartShelfFill/SmartShelfFill.log`.
3. Check the run marker: if the previous session crashed during a run, log it.
4. Compare the game version and the SHA-256 of `Assembly-CSharp.dll` with the tested build.
5. Self-test: `GameFields.Initialize` sets up every private field accessor; `ApiRequirementCheck` verifies every public game
   member listed in `GameApiRequirements`. Missing required members disable the mod; missing optional members disable only
   the affected feature (own hint texts, Restock all, restock at end of day).

### Every frame (`Plugin.Update`)

- If the mod is disabled: cancel a running Restock all, reset the day-end trigger, return.
- `RestockAllRunner.Tick()`: advances a running pass by one step (returns immediately when idle).
- `CheckDayEnd()`: polls `EndOfDayReportScreen.IsActive()`; `DayEndTrigger` turns the rising edge into one event.
- Restock key: start or cancel Restock all. Fill key: `F6Runner.OnHotkey()` (ignored while Restock all runs).

Without a key press and without a running pass, nothing is searched and nothing is allocated.

### One fill action (`F6Runner.OnHotkey`)

1. `PlayerGuard.CanAct`: player present, F1 menu closed, no busy mode flag (menus, hands full, moving objects).
2. `GameWorld.FindTargetCompartment`: the slot the game itself is targeting.
3. Write the run marker, collect all delivery boxes (`GameWorld.CollectBoxes`, with worker and player claims).
4. `ShelfAction.Run` dispatches to `SalesSlotFiller` or `WarehouseSlotFiller`.
5. Log the outcome, show the hint (`GameHints`), delete the run marker.

### Restock all (`RestockAllRunner`)

`RestockAllPlan.Order` sorts all slots (sales first, emptiest first, nearest first) once at the start. Each frame,
`RestockAllRun.Step` processes slots until one of them needed real work (a game call), with at most 25 slots per step.
Boxes are collected afresh every frame because their state and the workers' claims change. The run object is dropped at the end.

## 3. Design decisions

### Call game methods, read fields, never write fields

Every change to the world goes through the method the game itself uses (`DispenseItem`, `SetOpenCloseBox`, `StoreBox`,
`DiscardBox`). This keeps save data, statistics, animations and other mods' patches consistent. Fields are only read.

### No Harmony patches

Events such as the end of the day are detected by polling cheap public state every frame. This avoids conflicts with other
mods and makes the mod robust against changes in method bodies.

### Ports and adapters

The core sees the game only through three interfaces (`IShelfSlot`, `IDeliveryBox`, `IEmptyBoxBin`). The adapters in
`SmartShelfFill/Game` contain no decisions. This makes every rule testable without Unity, including deliberately broken
game behaviour (a slot that always reports free space, a box that never opens, a game that refuses every call).

### Safety rule L1

After every game call the filler checks that the call had exactly the expected effect (one item moved, or the storage slot's
occupancy increased). If not, the action stops immediately and is never retried. Hard limits per key press cap the number of
attempts. Restock all additionally stops after three safety stops.

### Memory

- Adapters are created per action and forgotten afterwards; the core keeps no game objects beyond a call
  (tests use weak references to prove it).
- Everything long-lived has an upper bound: the run journal (64 entries) and the log file (two files of 1 MB).
- The core has no mutable static fields (enforced by a test).

### Error handling

Every entry point from the game (key press, frame step, day end) is wrapped in try/catch. Errors produce a readable report
(`ErrorReport`: action, last steps, first frame in the mod's code, full stack trace) and end the action; the game keeps running.
A crash of the game itself during a run is detected on the next start through the run marker.

### Game version safety

`GameApiRequirements` lists every public game member the mod calls; `GameFields` sets up every private field accessor.
Both are checked at start-up. A member missing after a game update therefore leads to a clear log message at start-up
instead of a `MissingMethodException` during play. Calls to optional members live in separate methods marked
`[MethodImpl(MethodImplOptions.NoInlining)]`, so a missing member surfaces as a catchable exception at the call site.

### Singletons

`CSingleton<T>.Instance` creates a GameObject when no instance exists. The mod always checks `InstanceExist()` first
or falls back to `FindFirstObjectByType<T>()`.

### Player feedback

The game has no text for "no matching box found", so the mod writes its own one-line English text into the game's hint
popup, exactly the way the game does it (`GameHints`). Texts live in `PlayerMessages` and are kept below about 58 characters.
If the popup cannot be used, the closest built-in game text is shown instead.

### Settings

All settings are defined in `SettingsCatalog` (section, key, description, order). Both menus build their pages from the
BepInEx config, so no menu-specific registration is needed. Section and key are the identity in the config file and are never
renamed after a release.

## 4. Logging

`ModLog` writes every message to the BepInEx log and to the mod's own file. Levels:

- **Info:** start-up summary, every action with work, setting changes.
- **Warn:** safety stops (with the last steps), disabled optional features, version mismatch.
- **Error:** error reports, failed self-test.
- **Debug:** every step; only with the `DebugLogging` setting.

## 5. Testing

- `SalesSlotFillerTests`, `WarehouseSlotFillerTests`, `RestockAllTests`, `DayEndTests`: behaviour per feature, named after
  the SPEC test IDs (T1, WT4, AT5, DT3, ...).
- `RulesTests`: box selection, player guard, disposal, dispatch.
- `RobustnessTests`: thousands of random shops and broken game behaviours; checks no crash, no retry, no overfilling,
  no foreign box touched, limits respected. Every case is reproducible by its seed.
- `MemoryTests`: no game object kept alive, bounded journal and log, no mutable statics.
- `DiagnosticsTests`: error reports, run marker, log rotation, version check, self-test.
- `TextTests`, `SettingsCatalogTests`: message lengths, readable names, menu order and config identity.

The plugin project itself needs the game's DLLs and is built locally; CI builds and tests the core.
