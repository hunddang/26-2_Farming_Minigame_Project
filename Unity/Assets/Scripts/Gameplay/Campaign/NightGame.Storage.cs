using System;
using System.Collections.Generic;
using UnityEngine;

namespace NightCafe
{
    public sealed partial class NightGame
    {
        [SerializeField] private CafeStorage[] storages;
        private readonly HashSet<CafeInteractable> storageSources = new();
        private readonly HashSet<InventoryItem> deposited = new();
        private readonly HashSet<InventoryItem> collectedDocuments = new();
        private readonly List<CafeStorage.Stock> visibleStock = new();
        private CafeStorage activeStorage, readingStorage;

        internal string OpenStorageName => activeStorage == null ? null : activeStorage.Interaction.title;
        internal int StorageItemCount => visibleStock.Count;
        internal InventoryItem StorageItemAt(int index) => index >= 0 && index < visibleStock.Count
            ? visibleStock[index].item : InventoryItem.None;
        internal bool HasInInventory(InventoryItem item) =>
            HeldItem == item || EquippedItem == item || Array.IndexOf(inventory, item) >= 0;

        internal string StorageItemName(int index)
        {
            var entry = visibleStock[index];
            return entry.item == InventoryItem.Badge && entry.source != null
                ? BadgeName(entry.source.taskIndex) : InventoryName(entry.item);
        }

        private void RegisterStorages()
        {
            if (storages == null) return;
            foreach (var storage in storages)
            {
                bool available = storage.day == 0 || storage.day == Day;
                storage.gameObject.SetActive(available);
                storage.nearbyLabel.SetActive(false);
                if (available) World.Interactables.Add(storage.Interaction);
                foreach (var entry in storage.stock)
                {
                    storageSources.Add(entry.source);
                    if (entry.item != InventoryItem.Recipe)
                        foreach (var visual in entry.source.GetComponentsInChildren<SpriteRenderer>(true)) visual.enabled = false;
                }
            }
        }

        private void RefreshStorageLabels()
        {
            if (storages == null) return;
            bool show = !InputBlocked;
            Vector2 player = World.Player.PlanPosition;
            int room = CafeWorld.RoomLayer(player);
            foreach (var storage in storages)
            {
                bool nearby = show && storage.isActiveAndEnabled && storage.gameObject.layer == room
                    && storage.Interaction.AllowsInteractionFrom(player)
                    && Vector2.Distance(storage.Interaction.InteractionPoint, player) < tuning.interactionDistance + .45f;
                if (storage.nearbyLabel.activeSelf != nearby) storage.nearbyLabel.SetActive(nearby);
            }
        }

        private void RefreshStorageStock()
        {
            visibleStock.Clear();
            if (activeStorage == null) return;
            foreach (var entry in activeStorage.stock)
                if (IsStockAvailable(entry)) visibleStock.Add(entry);
            foreach (var item in activeStorage.deposited) visibleStock.Add(new CafeStorage.Stock { item = item });
        }

        private bool IsStockAvailable(CafeStorage.Stock entry)
        {
            if (!entry.source.isActiveAndEnabled) return false;
            if (deposited.Contains(entry.item)) return false;
            if (entry.item == InventoryItem.Badge) return Fifth.SelectedBadge != entry.source.taskIndex;
            if (HasInInventory(entry.item)) return false;
            return entry.item switch
            {
                InventoryItem.RuleBook => !ownsRuleBook,
                InventoryItem.Flashlight => !ownsFlashlight,
                InventoryItem.Recipe => !Session.RecipeRead,
                InventoryItem.WaterCup => Later.Water == WaterState.None && !Later.WetCloth,
                InventoryItem.Cloth => !Later.HasCloth,
                InventoryItem.Eraser => Later.Warehouse && !Later.HasEraser,
                InventoryItem.Roster => !Fifth.RosterRead && !collectedDocuments.Contains(entry.item),
                InventoryItem.Accident => !Fifth.AccidentRead && !collectedDocuments.Contains(entry.item),
                _ => true
            };
        }

        private bool CanTakeStock(CafeStorage.Stock entry)
        {
            if (entry.item is >= InventoryItem.Milk and <= InventoryItem.Cream)
                return Session.Collect(entry.source.ingredient);
            switch (entry.item)
            {
                case InventoryItem.RuleBook: ownsRuleBook = true; break;
                case InventoryItem.Flashlight: ownsFlashlight = true; break;
                case InventoryItem.Recipe: Session.RecipeRead = true; break;
                case InventoryItem.WaterCup:
                case InventoryItem.Cloth:
                case InventoryItem.Eraser:
                    Later.Act(entry.source.nightAction);
                    return entry.item switch
                    {
                        InventoryItem.WaterCup => Later.Water == WaterState.Empty,
                        InventoryItem.Cloth => Later.HasCloth,
                        _ => Later.HasEraser
                    };
                case InventoryItem.Extinguisher: Fourth.CollectExtinguisher(); return Fourth.HasExtinguisher;
                case InventoryItem.Net:
                case InventoryItem.Anchor:
                    Fourth.Collect(entry.item == InventoryItem.Net);
                    return entry.item == InventoryItem.Net ? Fourth.HasNet : Fourth.HasAnchor;
                case InventoryItem.Roster:
                case InventoryItem.Accident: collectedDocuments.Add(entry.item); break;
                case InventoryItem.Badge:
                    Fifth.TakeBadge(entry.source.taskIndex);
                    return Fifth.SelectedBadge == entry.source.taskIndex;
                case InventoryItem.VictimCup: Fifth.TakeCup(); return Fifth.HasCup;
            }
            return true;
        }

        internal void TakeStorageItem(int index)
        {
            if (!InventoryOpen || activeStorage == null || index < 0 || index >= visibleStock.Count) return;
            var entry = visibleStock[index];
            bool chooseBadge = entry.item == InventoryItem.Badge && entry.source != null;
            bool swapHeldBadge = chooseBadge && HeldItem == InventoryItem.Badge;
            int slot = chooseBadge ? Array.IndexOf(inventory, InventoryItem.Badge) : -1;
            if (slot < 0) slot = Array.IndexOf(inventory, InventoryItem.None);
            if (slot < 0 && !swapHeldBadge)
            {
                view.inventory.ShowStorageFeedback("인벤토리에 빈칸이 없다.");
                return;
            }
            if (entry.source == null)
            {
                if (!activeStorage.deposited.Remove(entry.item)) return;
                deposited.Remove(entry.item);
            }
            else if (!IsStockAvailable(entry) || !CanTakeStock(entry))
            {
                view.inventory.ShowStorageFeedback("지금은 이 물건을 챙길 수 없다.");
                return;
            }
            if (!swapHeldBadge) inventory[slot] = entry.item;
            if (entry.item == InventoryItem.Recipe && entry.source != null) entry.source.gameObject.SetActive(false);
            audioCues?.PlayPickup();
            RefreshStorageStock();
            RefreshInventory();
        }

        internal void StoreInventoryItem(int index)
        {
            if (!InventoryOpen || activeStorage == null || inventory[index] == InventoryItem.None) return;
            var item = inventory[index];
            // Leave room for stock that unlocks later in the night or reappears after use.
            int used = activeStorage.deposited.Count;
            foreach (var entry in activeStorage.stock)
                if (!activeStorage.deposited.Contains(entry.item) && entry.item != item) used++;
            if (used >= InventoryCapacity)
            {
                view.inventory.ShowStorageFeedback("보관함에 빈칸이 없다.");
                return;
            }
            inventory[index] = InventoryItem.None;
            activeStorage.deposited.Add(item);
            deposited.Add(item);
            RefreshStorageStock();
            RefreshInventory();
        }

        private void OpenStorage(CafeStorage storage)
        {
            if (!storage.isActiveAndEnabled) return;
            activeStorage = storage;
            RefreshStorageStock();
            OpenInventory();
        }

        private void DiscardStoredIngredients()
        {
            if (storages == null) return;
            foreach (var storage in storages)
                storage.deposited.RemoveAll(item => item is >= InventoryItem.Milk and <= InventoryItem.Cream);
            deposited.RemoveWhere(item => item is >= InventoryItem.Milk and <= InventoryItem.Cream);
        }
    }
}
