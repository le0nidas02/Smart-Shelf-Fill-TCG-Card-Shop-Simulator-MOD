using System.Collections.Generic;
using SmartShelfFill.Core;
using TMPro;
using UnityEngine;

namespace SmartShelfFill.Game
{
    /// <summary>
    /// Every PUBLIC game member the mod uses. The start-up self-test checks that they still exist.
    /// (Private fields are checked by <see cref="GameFields.Initialize"/>.)
    ///  - <see cref="All"/>: required. If one is missing, the mod switches itself off.
    ///  - <see cref="Optional"/>: own hint texts and product names. If one is missing, the built-in game texts are used.
    ///  - <see cref="ForRestockAll"/>: Restock all. If one is missing, only Restock all is off.
    ///  - <see cref="ForDayEnd"/>: Restock all at the end of the day. If one is missing, only the automatic restock is off.
    /// Every new game call in the code must be listed here.
    /// </summary>
    internal static class GameApiRequirements
    {
        internal static IEnumerable<ApiRequirement> Optional()
        {
            // Own text in the hint popup (GameHints)
            yield return ApiRequirement.Method(typeof(CSingleton<NotEnoughResourceTextPopup>), "InstanceExist");
            yield return ApiRequirement.Method(typeof(CSingleton<NotEnoughResourceTextPopup>), "get_Instance");
            yield return ApiRequirement.Field(typeof(NotEnoughResourceTextPopup), "m_ShowTextGameObjectList", typeof(List<GameObject>));
            yield return ApiRequirement.Field(typeof(NotEnoughResourceTextPopup), "m_ShowTextList", typeof(List<TextMeshProUGUI>));

            // Product name as shown by the game (GameConvert.ProductDisplayName)
            yield return ApiRequirement.Method(typeof(CSingleton<InventoryBase>), "InstanceExist");
            yield return ApiRequirement.Method(typeof(InventoryBase), "GetItemData", typeof(EItemType));
            yield return ApiRequirement.Method(typeof(ItemData), "GetName");
            yield return ApiRequirement.Field(typeof(ItemData), "name", typeof(string));

            // Not here: Shelf/CardItemCombiShelf.GetItemCompartmentList (slot number in the log, GameSlot.Index).
            // That has its own fallback and must not switch off the hint texts.
        }

        /// <summary>Game members for "Restock all" (GameWorld.CollectAllSlots). If one is missing, only Restock all is off; the fill key keeps working.</summary>
        internal static IEnumerable<ApiRequirement> ForRestockAll()
        {
            yield return ApiRequirement.Method(typeof(CSingleton<ShelfManager>), "InstanceExist");
            yield return ApiRequirement.Method(typeof(CSingleton<ShelfManager>), "get_Instance");
            yield return ApiRequirement.Method(typeof(ShelfManager), "GetShelfList");
            yield return ApiRequirement.Method(typeof(ShelfManager), "GetCardItemCombiShelfList");
            yield return ApiRequirement.Field(typeof(ShelfManager), "m_WarehouseShelfList", typeof(List<WarehouseShelf>));
            yield return ApiRequirement.Method(typeof(Shelf), "GetItemCompartmentList");
            yield return ApiRequirement.Method(typeof(CardItemCombiShelf), "GetItemCompartmentList");
            yield return ApiRequirement.Method(typeof(WarehouseShelf), "GetStorageCompartmentList");
            yield return ApiRequirement.Method(typeof(InteractableStorageCompartment), "GetShelfCompartment");
        }

        /// <summary>Game members for "Restock at end of day" (GameWorld.IsEndOfDayReportOpen).</summary>
        internal static IEnumerable<ApiRequirement> ForDayEnd()
        {
            yield return ApiRequirement.Method(typeof(CSingleton<EndOfDayReportScreen>), "InstanceExist");
            yield return ApiRequirement.Method(typeof(EndOfDayReportScreen), "IsActive");
        }

        internal static IEnumerable<ApiRequirement> All()
        {
            // Delivery box
            yield return ApiRequirement.Method(typeof(InteractablePackagingBox_Item), "DispenseItem", typeof(bool), typeof(ShelfCompartment));
            yield return ApiRequirement.Method(typeof(InteractablePackagingBox_Item), "SetOpenCloseBox", typeof(bool), typeof(bool));
            yield return ApiRequirement.Method(typeof(InteractablePackagingBox_Item), "ResetToggleOpenClose");
            yield return ApiRequirement.Method(typeof(InteractablePackagingBox_Item), "IsTogglingOpenClose");
            yield return ApiRequirement.Method(typeof(InteractablePackagingBox_Item), "IsBoxOpened");
            yield return ApiRequirement.Method(typeof(InteractablePackagingBox_Item), "IsStoringIntoSlot");
            yield return ApiRequirement.Method(typeof(InteractablePackagingBox_Item), "IsValidObject");
            yield return ApiRequirement.Method(typeof(InteractablePackagingBox_Item), "GetItemType");
            yield return ApiRequirement.Method(typeof(InteractableObject), "CanPickup");

            // Shelf slot
            yield return ApiRequirement.Method(typeof(ShelfCompartment), "HasEnoughSlot");
            yield return ApiRequirement.Method(typeof(ShelfCompartment), "GetItemCount");
            yield return ApiRequirement.Method(typeof(ShelfCompartment), "GetMaxItemCount");
            yield return ApiRequirement.Method(typeof(ShelfCompartment), "GetItemType");
            yield return ApiRequirement.Method(typeof(ShelfCompartment), "GetIndex");
            yield return ApiRequirement.Method(typeof(ShelfCompartment), "GetIsBigBox");

            // Player, managers, workers
            yield return ApiRequirement.Method(typeof(CSingleton<InteractionPlayerController>), "InstanceExist");
            yield return ApiRequirement.Method(typeof(CSingleton<InteractionPlayerController>), "get_Instance");
            yield return ApiRequirement.Method(typeof(InteractionPlayerController), "GetCurrentItemCompartment");
            yield return ApiRequirement.Method(typeof(InteractableStorageCompartment), "GetShelfCompartment");
            yield return ApiRequirement.Method(typeof(RestockManager), "GetItemPackagingBoxList");
            yield return ApiRequirement.Method(typeof(RestockManager), "GetMaxItemCountInBox", typeof(EItemType), typeof(bool));
            yield return ApiRequirement.Method(typeof(WorkerManager), "GetWorkerList");
            yield return ApiRequirement.Method(typeof(Worker), "GetCurrentItemBox");

            // Disposal
            yield return ApiRequirement.Method(typeof(InteractableEmptyBoxStorage), "HasStorageSpace");
            yield return ApiRequirement.Method(typeof(InteractableEmptyBoxStorage), "GetBoxStoredCount");
            yield return ApiRequirement.Method(typeof(InteractableEmptyBoxStorage), "StoreBox", typeof(InteractablePackagingBox_Item), typeof(bool));
            yield return ApiRequirement.Method(typeof(InteractableTrashBin), "DiscardBox", typeof(InteractablePackagingBox), typeof(bool));

            // Hints in the game
            yield return ApiRequirement.Method(typeof(NotEnoughResourceTextPopup), "ShowText", typeof(ENotEnoughResourceText));
        }
    }
}
