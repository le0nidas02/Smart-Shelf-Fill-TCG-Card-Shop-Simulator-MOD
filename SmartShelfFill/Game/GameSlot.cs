using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using SmartShelfFill.Core;
using UnityEngine;

namespace SmartShelfFill.Game
{
    /// <summary>
    /// Connects a shelf slot of the game (ShelfCompartment) to the logic (<see cref="IShelfSlot"/>).
    /// Forwarding only, no logic of its own. Created anew for each key press and forgotten afterwards.
    /// </summary>
    internal sealed class GameSlot : IShelfSlot
    {
        internal GameSlot(ShelfCompartment compartment)
        {
            Compartment = compartment;
            Kind = DetectKind(compartment);
        }

        internal ShelfCompartment Compartment { get; }

        /// <summary>
        /// The slot no longer exists (shelf sold or packed up during "Restock all"; Unity reports destroyed objects as null).
        /// The slot then looks like "no product, no space" and is skipped instead of causing an error.
        /// </summary>
        private bool IsGone => Compartment == null;

        public SlotKind Kind { get; }

        /// <summary>
        /// Slot number, for logs only. Storage slots have an index in the game; sales slots do not
        /// (m_Index is only set for storage slots, IL v1.07), so their position in the shelf is used (from 0).
        /// </summary>
        public int Index => IsGone ? -1 : Kind == SlotKind.Sales ? PositionInShelf() : Compartment.GetIndex();

        public int Product => IsGone ? ProductId.None : (int)Compartment.GetItemType();

        public int Count => IsGone ? 0 : Compartment.GetItemCount();

        public int Capacity => IsGone ? 0 : Compartment.GetMaxItemCount();

        public int Reserved => IsGone ? 0 : GameFields.ReservedSlots(Compartment);

        public bool HasFreeSpace => !IsGone && Compartment.HasEnoughSlot();

        public bool HoldsBigBoxes => !IsGone && Compartment.GetIsBigBox();

        public Position3 Position => IsGone ? default(Position3) : GameConvert.ToPosition(Compartment.transform.position);

        public string Description => IsGone ? $"{KindText()} (removed)" : $"{KindText()} #{Index} in {OwnerText()}";

        /// <summary>Sales slot or storage slot? Determined by the linked shelf (also works for shelves from other mods).</summary>
        internal static SlotKind DetectKind(ShelfCompartment compartment)
        {
            if (GameFields.OwnerWarehouseShelf(compartment) != null)
                return SlotKind.Warehouse;

            if (GameFields.OwnerShelf(compartment) != null || GameFields.OwnerCombiShelf(compartment) != null)
                return SlotKind.Sales;

            return SlotKind.Other;
        }

        /// <summary>Position in the slot list of the shelf. For the log only, so it must never disturb a run.</summary>
        private int PositionInShelf()
        {
            try
            {
                int position = LookUpPositionInShelf(Compartment);
                return position >= 0 ? position : Compartment.GetIndex();
            }
            catch (Exception)
            {
                return Compartment.GetIndex();
            }
        }

        /// <summary>Separate method (NoInlining), so a method missing after a game update is caught by the caller.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int LookUpPositionInShelf(ShelfCompartment compartment)
        {
            List<ShelfCompartment> compartments = null;

            Shelf shelf = GameFields.OwnerShelf(compartment);
            if (shelf != null)
            {
                compartments = shelf.GetItemCompartmentList();
            }
            else
            {
                CardItemCombiShelf combiShelf = GameFields.OwnerCombiShelf(compartment);
                if (combiShelf != null)
                    compartments = combiShelf.GetItemCompartmentList();
            }

            return compartments != null ? compartments.IndexOf(compartment) : -1;
        }

        private string KindText()
        {
            switch (Kind)
            {
                case SlotKind.Sales: return "sales slot";
                case SlotKind.Warehouse: return "storage slot";
                default: return "slot";
            }
        }

        private string OwnerText()
        {
            Component owner = GameFields.OwnerWarehouseShelf(Compartment);
            if (owner == null)
                owner = GameFields.OwnerShelf(Compartment);
            if (owner == null)
                owner = GameFields.OwnerCombiShelf(Compartment);

            return owner != null
                ? $"{owner.GetType().Name} '{owner.gameObject.name}'"
                : $"'{Compartment.gameObject.name}' (no shelf)";
        }
    }

    /// <summary>Small conversions between game types and logic types.</summary>
    internal static class GameConvert
    {
        internal static Position3 ToPosition(Vector3 v) => new Position3(v.x, v.y, v.z);

        /// <summary>
        /// Unique product name for the log: the enum name, also for products from content mods
        /// (Enhanced Prefab Loader adds the names), e.g. "EXTeamMagmavsTeamAquaBoosterBox".
        /// </summary>
        internal static string ProductName(int productId) => ((EItemType)productId).ToString();

        /// <summary>Readable name made from the enum name, e.g. "EX Team Magmavs Team Aqua Booster Box".</summary>
        internal static string ReadableProductName(int productId) => Words.FromIdentifier(ProductName(productId));

        /// <summary>
        /// Product name for player messages, as the game shows it (translated).
        /// If the game has none (e.g. some products from content mods), the readable enum name.
        /// </summary>
        internal static string ProductDisplayName(int productId)
        {
            try
            {
                string name = GameItemName(productId);
                if (!string.IsNullOrWhiteSpace(name))
                    return name.Trim();
            }
            catch (Exception)
            {
                // Product without an entry in the game's product list -> name from the enum (below)
            }

            return ReadableProductName(productId);
        }

        /// <summary>Separate method (NoInlining), so lookup errors are caught by the caller.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string GameItemName(int productId)
        {
            // Rule 14 (CLAUDE.md): never call CSingleton.Instance blindly; GetItemData uses it internally.
            if (productId == ProductId.None || !CSingleton<InventoryBase>.InstanceExist())
                return null;

            ItemData data = InventoryBase.GetItemData((EItemType)productId);
            if (data == null)
                return null;

            string translated = data.GetName();
            return string.IsNullOrWhiteSpace(translated) ? data.name : translated;
        }
    }
}
