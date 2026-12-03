# Game API notes (Assembly-CSharp.dll, game version 1.07)

This document lists the game types, members and behaviours the mod relies on.

- **Source of names and signatures:** metadata dump created with `tools/dnmeta.py`
  (kept locally in `reference/`, not part of the repository).
- **Source of behaviour:** the IL of the game methods, read with `tools/ildump.py`. Behaviour marked as *verified*
  was read in the IL and, where possible, confirmed in game.
- **Game build:** `Assembly-CSharp.dll` SHA-256 `bc83eec70f3feea51a2271f3eced3589ea09a4d41061e7ff8702dee3b3a9b227`.
  The mod compares this hash at start-up and warns if it differs.

All game types live in the global namespace. Many managers are singletons (`CSingleton<T>`).

> **Important:** `CSingleton<T>.Instance` *creates* a new GameObject when no instance exists.
> Always call `CSingleton<T>.InstanceExist()` first (a static flag without side effects), or fall back to
> `UnityEngine.Object.FindFirstObjectByType<T>()`, which never creates anything. See `Game/GameWorld.FindPlayer`.
> `InteractionPlayerController.m_Instance` exists but is **never** assigned by the game.

---

## 1. Types and members

### Shelf slot: `ShelfCompartment : MonoBehaviour`

Fields (selection): `Shelf m_Shelf`, `CardItemCombiShelf m_CardItemCombiShelf`, `WarehouseShelf m_WarehouseShelf`,
`bool m_CanPutItem`, `bool m_CanPutBox`, `bool m_CanLockItemLabel`, `EItemType m_ItemType` (the label),
`int m_ItemAmount`, `int m_MaxItemCount`, `int m_Index`, `List<Item> m_StoredItemList`,
`List<InteractablePackagingBox_Item> m_InteractablePackagingBoxList`, `List<StoredBoxRecord> m_StoredBoxRecordList`,
`int m_ReservedSlotCount`, `bool m_IsBigBox`.

Methods:

- `EItemType GetItemType()`, `int GetItemCount()`, `int GetMaxItemCount()`, `bool HasEnoughSlot()`
- `void AddItem(Item item, bool addToFront)`, `void RemoveItem(Item item)`, `Item TakeItemToHand(bool getLastItem)`
- `void SetCompartmentItemType(EItemType)`, `void RemoveLabel(bool playSound)`, `EItemType CheckItemType(EItemType)`
- `void ReserveStoreSlot()`, `void ReleaseStoreSlot()`, `Transform GetEmptySlotTransform()`
- `int GetIndex()`, `int GetWarehouseIndex()`, `bool GetIsBigBox()`
- Storage side: `AddBox`, `RemoveBox`, `AddStoredBoxRecord`, `TryPopLastStoredBoxRecord(ref StoredBoxRecord)`,
  `GetTotalStoredItemAmount()`, `CheckBoxType(bool isBigBox)`, `CheckBoxItemType(EItemType)`, `GetMaxBoxCount(bool isBigBox)`

`StoredBoxRecord` (struct): `EItemType itemType`, `int amount`, `bool isBigBox`. A box that exists only as data in storage.

### Sales shelf: `Shelf : InteractableObject`

`List<ShelfCompartment> GetItemCompartmentList()`, `ShelfCompartment GetNonFullItemCompartment(EItemType, bool ignoreNoneType)`,
`List<ShelfCompartment> GetNonFullItemCompartmentList(EItemType, bool ignoreNoneType)`, `bool HasEmptyItemSlotOnShelf()`.
Other shelf types: `WarehouseShelf` (storage), `CardShelf`, `CardItemCombiShelf : CardShelf`, `TournamentPrizeShelf`.

### Storage shelf: `WarehouseShelf : InteractableObject`

- `ShelfCompartment GetNonFullItemCompartment(EItemType itemType, bool isBigBox, bool ignoreNoneType)`
- `List<ShelfCompartment> GetNonFullItemCompartmentList(EItemType, bool isBigBox, bool ignoreNoneType)`
- `ShelfCompartment GetWarehouseCompartment(int index)`, `List<InteractableStorageCompartment> GetStorageCompartmentList()`, `int GetIndex()`

`InteractableStorageCompartment : InteractableObject` (the clickable storage slot): `ShelfCompartment GetShelfCompartment()`.

### Delivery box: `InteractablePackagingBox_Item : InteractablePackagingBox : InteractableObject`

Fields: `EItemType m_ItemType`, `int m_ItemCount`, `bool m_IsBigBox`, `bool m_IsStored`, `bool m_IsBoxOpened`,
`bool m_PreventWorkerTakeBox`, `ShelfCompartment m_ItemCompartment`, `ShelfCompartment m_BoxStoredCompartment`,
`int m_StoredWarehouseShelfIndex`, `bool m_HasReservedStoreSlot`, `bool m_MarkForDataOnlyDestroy`.

Methods:

- `void DispenseItem(bool isPlayer, ShelfCompartment target)`: left click with the box in the hands (see section 2).
- `void RemoveItemFromShelf(bool isPlayer, ShelfCompartment target)`: right click, item back into the box.
- `EItemType GetItemType()`, `bool IsBoxOpened()`, `void SetOpenCloseBox(bool isOpen, bool isPlayer)`,
  `void ForceSetOpenCloseInstant(bool isOpen)`, `void ResetToggleOpenClose()`
- `bool CanWorkerTakeBox()`, `bool IsValidObject()`, `bool IsStoringIntoSlot()`, `ShelfCompartment GetBoxStoredCompartment()`
- Base class `InteractableObject`: `bool CanPickup()`, field `bool m_IsBeingHold`.

### Box management: `RestockManager` (singleton, static methods)

- `List<InteractablePackagingBox_Item> GetItemPackagingBoxList()`
- `List<PackageBoxCandidate> GetPackageBoxCandidateList(bool includeStoredItem)`
- `InteractablePackagingBox_Item MaterializeStoredCandidate(PackageBoxCandidate)` (data-only box to real box)
- `int GetMaxItemCountInBox(EItemType, bool isBigBox)`

### Shelf management: `ShelfManager` (singleton)

`static List<Shelf> GetShelfList()`, `static List<CardItemCombiShelf> GetCardItemCombiShelfList()`,
public instance field `List<WarehouseShelf> m_WarehouseShelfList`.
The static getters read `CSingleton<ShelfManager>.Instance`, so check `InstanceExist()` first.
Storage shelves register through `ShelfManager.InitWarehouseShelf`; shelves added by other mods register in the same lists.

### Player: `InteractionPlayerController` (singleton)

- `static ShelfCompartment GetCurrentItemCompartment()`: the slot the game is targeting (also with empty hands; verified in game).
- Fields: `InteractablePackagingBox_Item m_CurrentHoldingItemBox`, `InteractablePackagingBox m_CurrentHoldingBox`,
  `InteractableStorageCompartment m_CurrentStorageCompartment` (targeted storage slot).
- Mode flags (`m_IsInUIMode`, `m_IsPhoneScreenMode`, `m_IsHoldBoxMode`, `m_IsMovingObjectMode`, ...): the full list the mod
  checks is `PlayerGuard.BusyModeFields` in `SmartShelfFill.Core/Rules/PlayerGuard.cs`.

### Workers: `Worker`, `WorkerManager`

- `static List<Worker> WorkerManager.GetWorkerList()`
- `InteractablePackagingBox_Item Worker.GetCurrentItemBox()`, private fields `m_CurrentHoldItemBox`, `m_LastStoredItemBox`.

### Disposing of empty boxes

- `InteractableEmptyBoxStorage`: `bool HasStorageSpace()`, `void StoreBox(InteractablePackagingBox_Item box, bool isPlayer)`, `int GetBoxStoredCount()`
- `InteractableTrashBin`: `void DiscardBox(InteractablePackagingBox box, bool isPlayer)`

### Hint popup: `NotEnoughResourceTextPopup : CSingleton<NotEnoughResourceTextPopup>`

`static void ShowText(ENotEnoughResourceText)`, public fields `List<GameObject> m_ShowTextGameObjectList`,
`List<TextMeshProUGUI> m_ShowTextList`. Relevant enum values:
`GenericNoSlot=4, ShelfNoItem=5, ShelfNoSlot=6, ShelfWrongItemType=7, BoxNoItem=8, BoxNoSlot=9, BoxWrongItemType=10,
HandFull=11, CanOnlyPutItemOnThisShelf=17, CanOnlyStoreBoxOnThisShelf=18, CannotStoreEmptyBox=19,
CannotMixDifferentBoxSizes=20, CanOnlyStoreEmptyBox=55, CannotStoreWrongBoxSize=56`.
No value means "no matching box found", which is why the mod shows its own texts.

### Products: `EItemType`, `ItemData`, `InventoryBase`

`EItemType` is an enum (`None` = no label). Content mods add values (for example 200086).
`static ItemData InventoryBase.GetItemData(EItemType)` returns the item data; `ItemData.GetName()` is the translated name.
`GetItemData` uses the enum value as an index into the item list; values outside it return an empty `ItemData`, so the mod
falls back to the enum name split into words. `GetItemData` uses `CSingleton<InventoryBase>.Instance` internally.

### End of day: `EndOfDayReportScreen`, `LightManager`

`static bool EndOfDayReportScreen.IsActive()`, `static bool LightManager.GetHasDayEnded()`. Details in section 2.

---

## 2. Verified behaviour

### `DispenseItem(bool isPlayer, ShelfCompartment target)`

- Returns early if `!CanPickup()` (the box is flying, `m_IsLerpingToPos`).
- **Target accepts boxes (`m_CanPutBox`, storage slot): stores the whole box.** Requirements: the box content has a product and
  more than 0 items; `CheckBoxType(isBig)` (an empty slot takes the box size); `HasEnoughSlot()`; `CheckBoxItemType(type)`.
  An **open box is closed first** (`m_IsTogglingOpenClose = false; SetOpenCloseBox(false, isPlayer)`). Then `ReserveStoreSlot()`,
  the box flies into the slot, `m_IsStored = true`, `m_MarkForDataOnlyDestroy = true`; after the flight it becomes a
  `StoredBoxRecord` and the object disappears.
- **Otherwise (sales slot): exactly one item.** The box must be **open**; if not, it only calls `OnPressOpenBox()`, which opens
  **as the player** and sets `m_PreventWorkerTakeBox = true`. Then `m_CanPutItem`, content > 0, `CheckItemType(boxType)`
  (an empty slot takes the box's product), `HasEnoughSlot()`, same product: the first item flies onto the shelf;
  `target.AddItem` and `box.RemoveItem` happen **immediately**, so the counts are correct at once.
- Hint popups appear only when `isPlayer == true`.
- The game only requires content > 0 for storing. Storing **full** boxes only is the mod's own rule (SPEC W3).

### Opening a box: `SetOpenCloseBox(bool isOpen, bool isPlayer)`

- Ignored while `m_IsTogglingOpenClose` is set. Every call sets this lock and adds the box to
  `RestockManager.m_PackageBoxDelayedResetOpenCloseList`. `RestockManager.Update` advances only the **first** entry's timer and
  releases it after 0.85 s, so the queue releases **one box every 0.85 s for the whole shop**. With hundreds of entries a closed box
  stays locked for minutes (observed in game with a pallet delivery mod and after large Restock all runs).
  `IsTogglingOpenClose()` reads the lock; `ResetToggleOpenClose()` (public, also called by the queue and by
  `ForceSetOpenCloseInstant`) clears it and refreshes the box visuals. The mod calls it before opening a locked, closed box (SPEC S16).
- The **first** opening creates the item objects synchronously (`m_ItemCompartment.SpawnItem(...)`). Before that only the number
  exists. Never use `ForceSetOpenCloseInstant(true)` to open a box: it creates no items.
- Only with `isPlayer == true` is `m_PreventWorkerTakeBox` set, so the mod always opens with `isPlayer: false`.

### Workers (reference behaviour)

- Stocking (`Worker.StateUpdate`): every `m_RestockTime`: closed box, `SetOpenCloseBox(true, false)`; open box,
  `DispenseItem(false, slot)`. An empty box goes to `AttemptFindTrashBin()`.
- Box choice (`AttemptFindBoxForRestock`) skips boxes of other workers through `WorkerManager.GetWorkerList()`,
  `GetCurrentItemBox()` and `m_LastStoredItemBox`. There is **no** "reserved" flag on the box; only these references.
- `m_LastStoredItemBox` is only read, never written, in the whole game, so in practice it is always null.

### Space and counts

- `ShelfCompartment.HasEnoughSlot()` = `m_ItemAmount + m_ReservedSlotCount < m_MaxItemCount` (also for storage slots).
- `GetEmptySlotTransform()` uses `m_ItemAmount + m_ReservedSlotCount`, so several boxes in the same frame get different places.
- `GetItemCount()` = `m_ItemAmount`; `GetFirstItem()` = `m_StoredItemList[0]` (throws on an empty list).
- `RemoveItem`: when the slot becomes empty, the label is cleared unless the game option "lock item label" is on.

### Taking a box out of storage: `RestockManager.MaterializeStoredCandidate`

Only the **last** box of a storage slot (a stack). `TryPopLastStoredBoxRecord` removes the record and creates the box in the slot.

### Disposal

- `InteractableTrashBin.DiscardBox(box, isPlayer)`: destroys the box; works from any distance.
- `InteractableEmptyBoxStorage.StoreBox(box, isPlayer)`: ignores boxes that are toggling open/closed; the box must be **empty**
  (popup 55 otherwise) and **big** (popup 56 for small boxes), the storage must not be full. These popups appear **always**,
  also without `isPlayer`, so the mod checks the conditions itself first.

### Hint popup: how the game shows a text

`NotEnoughResourceTextPopup.ShowText`: if the same value is already shown, nothing happens (reset after 2 s). Otherwise it
translates the text, takes the **first inactive** line of `m_ShowTextGameObjectList`, sets `m_ShowTextList[i].text` and activates
the line; the line fades out by itself. The mod does exactly the same with its own text (`Game/GameHints.cs`) and reuses its own
line while it is still visible.

### Slot numbers

`ShelfCompartment.m_Index` is only set for **storage slots** (`InteractableStorageCompartment.InitWarehouseShelf`).
Sales slots always have 0, so the mod logs their position in `Shelf.GetItemCompartmentList()`.

### End of day

- Trigger: `InteractionPlayerController.Update` reacts to the "next day" action (`EGameAction` 25) or `KeypadEnter`, only when
  `LightManager.GetHasDayEnded()`. With customers in the checkout queue a confirmation screen (`ConfirmGoNextDayScreen`) appears
  first. Both paths call `InteractionPlayerController.ShowGoNextDayScreen()`, which calls `ShelfManager.OnPressGoNextDay()`,
  `WorkerManager.OnPressGoNextDay()` and `EndOfDayReportScreen.OpenScreen()`.
- `EndOfDayReportScreen.OpenScreen()` shows the report, locks movement, shows the cursor, sets `m_IsActive = true` and
  **saves immediately**: `ShelfManager.SaveInteractableObjectData(false)` and `CGameManager.SaveGameData(0)` (0 = autosave slot).
- `EndOfDayReportScreen.IsActive()` returns `Instance.m_IsActive`; check `CSingleton<EndOfDayReportScreen>.InstanceExist()` first.
- "Next day": `OnPressGoNextDay` starts `DelayGoNextDay`: after 0.5 s `CloseScreen()` (`m_IsActive = false`), then
  `LightManager.GoNextDay()` (only increments the day; **no** scene reload), a loading screen and event costs.
- Other save points: `PauseScreen.OpenScreen` (shelves), `PauseScreen.OnPressBackMenu` (everything),
  `CGameManager.OnApplicationQuit` (game data only).

### Player mode flags

`InteractionPlayerController.Update` evaluates flags such as `m_IsInUIMode`, `m_IsPhoneScreenMode`, `m_IsDecoScreenMode`.
The mouse cursor is **not** a reliable signal: after Alt-Tab it is visible although no menu is open.

---

## 3. Settings menus of other mods

### F1: BepInEx Configuration Manager v19.1 (`com.bepis.bepinex.configurationmanager`)

- Lists every plugin with config entries. Categories (sections) are sorted **alphabetically**.
- Within a category: `Order` **descending** (higher = further up), then display name.
- Reads tags from `ConfigDescription.Tags`: a class named **`ConfigurationManagerAttributes`** (matched by name).
  Every public, non-null instance field is copied to the property of the same name (`Order`, `DispName`, `IsAdvanced`, ...).
- `bool DisplayingWindow` (public property) is true while the window is open. It sets no game state, so the mod checks it itself.

### Tablet: QOL ShopOS 1.2.4 (`com.qolmods.shopos`), app "Mod Config"

- Lists every plugin from `Chainloader.PluginInfos` with at least one visible setting. **No registration needed.**
- Sections are sorted **alphabetically**; settings appear in **binding order**.
- The name is the key split into words ("FillKey" becomes "Fill Key"); `DispName` and `Order` are not read.
- Descriptions are cut to **150 characters**.
- Opening the tablet calls `InteractionPlayerController.OnEnterPhoneScreenMode()`, so the player guard blocks the keys by itself.

---

## 4. Compatibility notes

- **Furniture Overhaul:** its storage racks are real `WarehouseShelf` objects and its retail shelves are real `Shelf` objects,
  so the mod handles them like vanilla shelves. Furniture Overhaul patches some game methods the mod also uses (for example
  storing boxes); because the mod calls the game methods instead of bypassing them, those rules still apply.
- **Content mods (Enhanced Prefab Loader):** a preloader patch adds `EItemType` values. The mod compares products only by value.
- **Hash check:** Enhanced Prefab Loader patches `Assembly-CSharp` while loading, so `Assembly.Location` can be empty. The mod
  hashes the file in `Paths.ManagedPath` instead.
