using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NightCafe
{
    public sealed class InventoryView : MonoBehaviour
    {
        public InventoryCell[] cells;
        public InventoryCell hand, equipment;
        public GameObject actionPopup;
        public Text[] actionLabels;
        public Text controls;
        public Sprite[] icons;
        public RectTransform personalPanel;
        public GameObject storagePanel;
        public InventoryCell[] storageCells;
        public Text storageTitle, storageFeedback;

        private enum ItemAction { Equip, Read, Move, Unequip, Deposit }
        private readonly ItemAction[] actions = new ItemAction[3];
        private const int Columns = 4;
        private NightGame game;
        private int selected, personalSelection, moveSource = -1, actionCount, actionIndex, hudSibling;
        private int HandIndex => cells.Length;
        private int EquipmentIndex => cells.Length + 1;
        private int StorageStart => cells.Length + 2;
        private bool StorageOpen => storagePanel != null && storagePanel.activeSelf;
        private Transform Hud => hand.transform.parent;

        internal void Bind(NightGame owner)
        {
            game = owner;
            hudSibling = Hud.GetSiblingIndex();
            SetOpen(false);
        }

        internal void SetOpen(bool open)
        {
            if (open)
            {
                hudSibling = Hud.GetSiblingIndex();
                transform.SetAsLastSibling();
                Hud.SetAsLastSibling();
                if (storagePanel != null)
                {
                    bool showStorage = game.OpenStorageName != null;
                    storagePanel.SetActive(showStorage);
                    personalPanel.anchoredPosition = showStorage ? Vector2.down * 221 : Vector2.zero;
                    if (showStorage)
                    {
                        personalSelection = selected;
                        selected = StorageStart;
                        storageTitle.text = game.OpenStorageName;
                        ShowStorageFeedback("");
                    }
                }
            }
            else
            {
                Hud.SetSiblingIndex(hudSibling);
                if (moveSource >= 0) selected = moveSource;
                moveSource = -1;
                actionCount = 0;
                actionPopup.SetActive(false);
                if (StorageOpen)
                {
                    selected = personalSelection;
                    storagePanel.SetActive(false);
                }
            }
            gameObject.SetActive(open);
        }

        internal bool CancelSelection()
        {
            if (moveSource >= 0)
            {
                selected = moveSource;
                moveSource = -1;
                Refresh();
                return true;
            }
            if (actionCount == 0) return false;
            actionCount = 0;
            actionPopup.SetActive(false);
            Refresh();
            return true;
        }

        internal void HandleInput(Keyboard keys)
        {
            var direction = CafeUi.Arrow(keys);
            if (actionCount != 0)
            {
                actionIndex = Mathf.Clamp(actionIndex - direction.y, 0, actionCount - 1);
                PaintActions();
                if (keys.eKey.wasPressedThisFrame) ConfirmAction();
                return;
            }

            if (direction != Vector2Int.zero) MoveFocus(direction);
            if (keys.eKey.wasPressedThisFrame)
            {
                if (moveSource >= 0)
                {
                    int source = moveSource;
                    moveSource = -1;
                    game.MoveInventoryItem(source, selected);
                }
                else if (selected >= StorageStart)
                {
                    ShowStorageFeedback("");
                    game.TakeStorageItem(selected - StorageStart);
                    selected = Mathf.Min(selected, StorageStart + Mathf.Max(game.StorageItemCount - 1, 0));
                }
                else OpenActions();
            }
            Refresh();
        }

        private void MoveFocus(Vector2Int direction)
        {
            if (selected >= StorageStart)
            {
                int storageSlot = selected - StorageStart;
                int storageColumn = Mathf.Clamp(storageSlot % Columns + direction.x, 0, Columns - 1);
                int storageRow = storageSlot / Columns - direction.y;
                selected = storageRow >= 2 ? storageColumn
                    : StorageStart + Mathf.Max(storageRow, 0) * Columns + storageColumn;
                return;
            }

            if (selected >= HandIndex)
            {
                if (direction.y > 0) selected = selected == HandIndex ? cells.Length - Columns : cells.Length - 1;
                else if (direction.x != 0) selected = direction.x < 0 ? HandIndex : EquipmentIndex;
                return;
            }

            int column = selected % Columns;
            int row = selected / Columns;
            if (StorageOpen && direction.y > 0 && row == 0 && moveSource < 0)
            {
                selected = StorageStart + Columns + column;
                return;
            }
            if (direction.y < 0 && row == 1 && moveSource < 0)
            {
                selected = column < 2 ? HandIndex : EquipmentIndex;
                return;
            }
            selected = Mathf.Clamp(row - direction.y, 0, 1) * Columns
                + Mathf.Clamp(column + direction.x, 0, Columns - 1);
        }

        private void OpenActions()
        {
            var item = selected == HandIndex ? game.HeldItem
                : selected == EquipmentIndex ? game.EquippedItem : game.InventoryItemAt(selected);
            if (item == InventoryItem.None) return;

            if (selected >= HandIndex) actions[actionCount++] = ItemAction.Unequip;
            else
            {
                switch (NightGame.ItemKind(item))
                {
                    case InventoryItemKind.Hand:
                    case InventoryItemKind.Equipment:
                        actions[actionCount++] = ItemAction.Equip;
                        break;
                    case InventoryItemKind.Document:
                        actions[actionCount++] = ItemAction.Read;
                        break;
                }
                actions[actionCount++] = ItemAction.Move;
                if (StorageOpen) actions[actionCount++] = ItemAction.Deposit;
            }
            actionIndex = 0;
            actionPopup.SetActive(true);
            PaintActions();
        }

        private void PaintActions()
        {
            for (int i = 0; i < actionLabels.Length; i++)
            {
                var label = actionLabels[i];
                label.gameObject.SetActive(i < actionCount);
                if (i >= actionCount) continue;
                string action = actions[i] switch
                {
                    ItemAction.Equip => "장착",
                    ItemAction.Read => "읽기",
                    ItemAction.Move => "이동",
                    ItemAction.Deposit => game.OpenStorageName + "에 넣기",
                    _ => "해제"
                };
                label.text = (i == actionIndex ? "▶  " : "    ") + action;
                label.color = i == actionIndex ? CafeUi.Green : CafeUi.Paper;
            }
        }

        private void ConfirmAction()
        {
            var action = actions[actionIndex];
            actionCount = 0;
            actionPopup.SetActive(false);
            switch (action)
            {
                case ItemAction.Move:
                    moveSource = selected;
                    break;
                case ItemAction.Unequip:
                    game.UnequipInventoryItem(selected == HandIndex ? InventoryItemKind.Hand : InventoryItemKind.Equipment);
                    break;
                case ItemAction.Deposit:
                    ShowStorageFeedback("");
                    game.StoreInventoryItem(selected);
                    break;
                default:
                    game.UseInventoryItem(selected);
                    break;
            }
        }

        internal void Refresh()
        {
            bool open = gameObject.activeSelf;
            Paint(hand, game.HeldItem, open && selected == HandIndex);
            Paint(equipment, game.EquippedItem, open && selected == EquipmentIndex);
            if (!open) return;
            for (int index = 0; index < cells.Length; index++)
                Paint(cells[index], game.InventoryItemAt(index), selected == index, moveSource == index);
            if (StorageOpen)
            {
                for (int index = 0; index < storageCells.Length; index++)
                {
                    var item = game.StorageItemAt(index);
                    Paint(storageCells[index], item, selected == StorageStart + index);
                    if (item != InventoryItem.None) storageCells[index].label.text = game.StorageItemName(index);
                }
            }
            controls.text = moveSource >= 0
                ? (game.CanCombineInventoryItems(moveSource, selected) ? "E 조합" : "E 놓기") + "   ·   방향키 이동   ·   Backspace 취소"
                : "방향키 선택 · E 메뉴 · ↓ 손/장비 칸";
        }

        internal void ShowStorageFeedback(string message)
        {
            if (storageFeedback != null) storageFeedback.text = message;
        }

        private void Paint(InventoryCell cell, InventoryItem item, bool focused, bool moving = false)
        {
            bool inUse = item != InventoryItem.None && (cell == hand || cell == equipment);
            cell.PaintFrame(focused, moving || inUse);
            cell.icon.sprite = icons[(int)item];
            cell.icon.enabled = cell.icon.sprite != null;
            cell.label.text = game.InventoryName(item);
        }
    }
}
