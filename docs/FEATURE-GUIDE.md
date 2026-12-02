# Feature guide

How to add a feature to Smart Shelf Fill quickly and safely. Read [ARCHITECTURE.md](ARCHITECTURE.md) first for the big picture.

## 1. Where things go

| I want to ... | Files |
|---|---|
| add a setting | `SmartShelfFill.Core/Settings/SettingsCatalog.cs` (new `SettingInfo` and an entry in `All`), `SmartShelfFill/Plugin.cs` (`ConfigEntry` field and `BindConfig`), tests in `SettingsCatalogTests.cs` (order, names) |
| show a new message in the game | `SmartShelfFill.Core/Text/PlayerMessages.cs` (at most about 58 characters; `TextTests.AllMessages_FitIntoOneLine`) |
| add a key | a setting (above) plus the check in `Plugin.Update`; keep F1, F5 and F9 free (used by the game) |
| react to a game event | core: an edge or rule class (example: `Rules/DayEndTrigger.cs`); game: a query in `GameWorld` marked `[MethodImpl(MethodImplOptions.NoInlining)]`; `Plugin.Update` calls it inside try/catch |
| do something for every shelf | `GameWorld.CollectAllSlots()` and `RestockAllPlan` / `RestockAllRun` in the core |
| change which boxes are used | `SmartShelfFill.Core/Rules/BoxSelection.cs` (and `BoxSearch` for the reasons), tests in `RulesTests.cs` |
| read a private game field | `SmartShelfFill/Game/GameFields.cs` (field reference, checked at start-up) |
| call a public game member | call it in an adapter **and** list it in `SmartShelfFill/Game/GameApiRequirements.cs` (required, `Optional`, `ForRestockAll`, `ForDayEnd`, or a new group checked with `CheckOptionalGameParts` in `Plugin.Awake`) |
| reproduce an in-game situation in a test | `SmartShelfFill.Tests/Fakes/Fakes.cs` (`FakeSlot`, `FakeBox`, `FakeBin`) |

Rule of thumb: **decisions in the core** (with tests), **game access in `Game/`**, **sequencing and error handling in the runners**.

## 2. Checklist for a new feature

1. **Specify.** Add a section to `docs/SPEC.md` with requirement IDs (for example D1-D6) and test cases (DT1, ...).
2. **Understand the game.** Find types in the local metadata dump (`tools/dnmeta.py`), read the behaviour with
   `python3 tools/ildump.py "<Assembly-CSharp.dll>" "Type::Method"` and find callers with `--callers "Type::Method"`.
   Record the findings in `docs/GAME-API.md`. Do not build on an assumption about the game without checking the IL.
3. **Core.** Implement the logic and its tests (one test class per feature, named after the SPEC IDs).
   No mutable static fields (a test enforces this).
4. **Adapters.** Add the game calls; list new members in `GameApiRequirements`. Always `CSingleton<T>.InstanceExist()` before `.Instance`.
5. **Wire it up.** Hook it into a runner or `Plugin.Update`, everything inside try/catch. On an unexpected error, report once and
   switch off the feature, not the whole mod.
6. **Setting.** If needed, add one; automatic behaviour is **off** by default. Description in English, at most 150 characters.
7. **Texts.** Player messages in `PlayerMessages`; log messages in English.
8. **Version.** Keep `PluginVersion` in `Plugin.cs` and `<Version>` in `SmartShelfFill.csproj` equal.
   New feature: minor version (1.1.0 to 1.2.0); fix: patch version.
9. **Documentation.** `CHANGELOG.md`, `README.md` (features and settings), and this guide if a new extension point appears.
10. **Verify.** `build.cmd` (all tests, then the package), then test in game, including modded shelves and content-mod products.

**Example:** version 1.1.0 "Restock At End Of Day" follows exactly these steps: `DayEndTrigger` and
`PlayerGuard.CanRestockAtDayEnd` (core), `GameWorld.IsEndOfDayReportOpen` and `GameApiRequirements.ForDayEnd` (adapters),
`RestockAllRunner.OnDayEnd` and `Plugin.CheckDayEnd` (wiring), `DayEndTests` (tests).

## 3. Game members at a glance

Details are in [GAME-API.md](GAME-API.md).

| Topic | Member |
|---|---|
| Player | `CSingleton<InteractionPlayerController>` (not `m_Instance`), mode flags `m_Is...Mode` (`PlayerGuard`) |
| Targeted slot | `InteractionPlayerController.GetCurrentItemCompartment()`, storage slot via `GameFields.PlayerStorageCompartment` |
| All shelves | `ShelfManager.GetShelfList()`, `GetCardItemCombiShelfList()`, field `m_WarehouseShelfList` |
| All boxes | `RestockManager.GetItemPackagingBoxList()`; workers' boxes via `WorkerManager.GetWorkerList()` |
| Stock or store | `InteractablePackagingBox_Item.DispenseItem(bool isPlayer, ShelfCompartment)` (closes open boxes itself when storing) |
| Disposal | `InteractableEmptyBoxStorage.StoreBox`, `InteractableTrashBin.DiscardBox` |
| Hint popup | `NotEnoughResourceTextPopup` (`m_ShowTextGameObjectList`, `m_ShowTextList`) |
| End of day | `EndOfDayReportScreen.IsActive()`; opening the report saves immediately |
| Day events | `CEventPlayer_OnDayStarted`, `CEventPlayer_OnDayEnded` (via `CEventManager.AddListener`; not used yet) |
| Time and day | `LightManager.GetHasDayEnded()`, `GetPercentTillDayEnd()`, `CPlayerData.m_CurrentDay` |
| Saving | `PauseScreen.OpenScreen` (shelves), `PauseScreen.OnPressBackMenu`, `CGameManager.OnApplicationQuit` |

## 4. Pitfalls

- `CSingleton<T>.Instance` **creates** an object when none exists.
- `field` is a keyword inside properties in C# 14 (build error CS9273); do not use it as an identifier.
  The core targets netstandard2.1: no `record` or `init`.
- One line of the hint popup holds about 58 characters; a new hint replaces the mod's previous visible hint (`GameHints`).
- No Harmony patches; detect events by polling cheap state in `Update` (one or two calls per frame).
- Do not make a rule stricter than the game without a reason in the SPEC (an earlier version skipped open full boxes
  although the game closes them itself).
- Never commit private files or data; the pre-commit hook and CI check this (see [CONTRIBUTING.md](../CONTRIBUTING.md)).
