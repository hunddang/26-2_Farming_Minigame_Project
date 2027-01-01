using System;
using NightCafe;
using UnityEngine;
using UnityEngine.UI;

internal static class CafeInventoryAuthoring
{
    private const float Width = 1920;
    private const float Height = 1080;
    private const float CellSize = 130;

    public static void Build(NightGameView view)
    {
        var root = view.transform;
        var hand = Slot(root, "Held Item", 104, false);

        var shade = CafeUiAuthoring.Panel(root, "Inventory Overlay", 0, 0, Width, Height, new Color(.035f, .035f, .06f, .68f));
        Stretch(shade.rectTransform);
        shade.raycastTarget = true;
        var inventory = shade.gameObject.AddComponent<InventoryView>();
        inventory.hand = hand;
        view.inventory = inventory;

        var panel = CafeUiAuthoring.Panel(shade.transform, "Inventory Panel", 0, 0, 624, 418, CafeUi.Ink);
        panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = panel.rectTransform.pivot = Vector2.one * .5f;
        panel.rectTransform.anchoredPosition = Vector2.zero;
        CafeUiAuthoring.Label(panel.transform, "인벤토리", 30, 21, 420, 42, 30);
        CafeUiAuthoring.Label(panel.transform, "Tab 닫기", 446, 26, 148, 33, 21, CafeUi.Muted, TextAnchor.MiddleRight);

        inventory.cells = Grid(panel.transform);

        ConfigureKeyboard(inventory);
        inventory.icons = new Sprite[Enum.GetValues(typeof(InventoryItem)).Length];
        void Icon(InventoryItem item, string asset) => inventory.icons[(int)item] = CafeSceneAuthoring.Sprite(asset);
        Icon(InventoryItem.Milk, "milk"); Icon(InventoryItem.Chocolate, "chocolate"); Icon(InventoryItem.Almond, "almond");
        Icon(InventoryItem.Tapioca, "tapioca"); Icon(InventoryItem.Cream, "cream"); Icon(InventoryItem.Recipe, "recipe");
        Icon(InventoryItem.RuleBook, "book"); Icon(InventoryItem.WaterCup, "cup"); Icon(InventoryItem.Cloth, "paper");
        Icon(InventoryItem.Eraser, "note"); Icon(InventoryItem.Extinguisher, "extinguisher"); Icon(InventoryItem.Net, "capture-net");
        Icon(InventoryItem.Anchor, "anchor-pin"); Icon(InventoryItem.Roster, "paper"); Icon(InventoryItem.Accident, "book");
        Icon(InventoryItem.RepairRequest, "recipe"); Icon(InventoryItem.Diagram, "paper"); Icon(InventoryItem.Note, "note");
        Icon(InventoryItem.Badge, "staff-badge"); Icon(InventoryItem.VictimCup, "cup");
        Icon(InventoryItem.WetCloth, "wet-cloth");
        ConfigureEquipmentSlots(inventory);
        ConfigureStorage(inventory);
        shade.gameObject.SetActive(false);
    }

    internal static void ConfigureStorage(InventoryView inventory)
    {
        CafeStorageAuthoring.ConfigureInventoryArt(inventory);
        if (inventory.storagePanel != null) return;
        inventory.personalPanel = (RectTransform)inventory.transform.Find("Inventory Panel");
        var panel = CafeUiAuthoring.Panel(inventory.transform, "Storage Panel", 0, 0, 624, 418, CafeUi.Ink);
        panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = panel.rectTransform.pivot = Vector2.one * .5f;
        panel.rectTransform.anchoredPosition = Vector2.up * 221;
        inventory.storagePanel = panel.gameObject;
        inventory.storageTitle = CafeUiAuthoring.Label(panel.transform, "보관함", 30, 21, 420, 42, 30);
        CafeUiAuthoring.Label(panel.transform, "Tab 닫기", 446, 26, 148, 33, 21, CafeUi.Muted, TextAnchor.MiddleRight);
        inventory.storageCells = Grid(panel.transform);
        CafeUiAuthoring.Label(panel.transform, "방향키 선택 · E 꺼내기 · ↓ 아래 인벤토리",
            24, 350, 576, 28, 19, CafeUi.Muted, TextAnchor.MiddleCenter);
        inventory.storageFeedback = CafeUiAuthoring.Label(panel.transform, "", 24, 379, 576, 28, 18,
            CafeUi.Amber, TextAnchor.MiddleCenter);
        inventory.storageFeedback.name = "Storage Feedback";
        panel.gameObject.SetActive(false);

        var popup = (RectTransform)inventory.actionPopup.transform;
        popup.sizeDelta = new Vector2(308, 226);
        foreach (RectTransform child in popup)
        {
            child.sizeDelta = new Vector2(268, child.sizeDelta.y);
            if (child.GetComponent<Text>()?.text == "E 확인 · Backspace 취소") child.anchoredPosition = new Vector2(20, -184);
        }
        Array.Resize(ref inventory.actionLabels, 3);
        inventory.actionLabels[2] = CafeUiAuthoring.Label(popup, "보관함에 넣기", 20, 132, 268, 39, 22);
    }

    private static InventoryCell[] Grid(Transform panel)
    {
        var grid = CafeUiAuthoring.Rect(panel, "Slots", 34, 76, 556, 272);
        var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = Vector2.one * CellSize;
        layout.spacing = Vector2.one * 12;
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 4;
        var cells = new InventoryCell[NightGame.InventoryCapacity];
        for (int index = 0; index < cells.Length; index++)
            cells[index] = Slot(grid, $"Slot {index + 1}", CellSize, true);
        return cells;
    }

    internal static void ConfigureEquipmentSlots(InventoryView inventory)
    {
        if (inventory.equipment != null) return;
        var hand = inventory.hand;
        var root = inventory.transform.parent;
        var hud = CafeUiAuthoring.Rect(root, "Hand and Equipment HUD", 0, 0, 264, 150);
        hud.anchorMin = hud.anchorMax = hud.pivot = Vector2.zero;
        hud.anchoredPosition = Vector2.zero;
        hud.SetSiblingIndex(hand.transform.GetSiblingIndex());
        hand.transform.SetParent(hud, false);
        inventory.equipment = Slot(hud, "Equipped Item", 104, false);
        PositionHudSlot(hand, 24, "손");
        PositionHudSlot(inventory.equipment, 140, "장비");

        Array.Resize(ref inventory.icons, Enum.GetValues(typeof(InventoryItem)).Length);
        inventory.icons[(int)InventoryItem.Flashlight] = CafeSceneAuthoring.Sprite("flashlight-item");
    }

    internal static void ConfigureKeyboard(InventoryView inventory)
    {
        var panel = (RectTransform)inventory.transform.Find("Inventory Panel");
        panel.sizeDelta = new Vector2(panel.sizeDelta.x, 418);
        var oldHelp = panel.Find("Inventory Controls");
        if (oldHelp != null) UnityEngine.Object.DestroyImmediate(oldHelp.gameObject);
        var oldDragIcon = inventory.transform.Find("Drag Icon");
        if (oldDragIcon != null) UnityEngine.Object.DestroyImmediate(oldDragIcon.gameObject);
        inventory.controls = CafeUiAuthoring.Label(panel, "방향키 선택 · E 메뉴 · ↓ 손/장비 칸",
            24, 362, 576, 38, 19, CafeUi.Muted, TextAnchor.MiddleCenter);
        inventory.controls.name = "Inventory Controls";
        var popup = CafeUiAuthoring.Panel(panel, "Item Actions", 640, 82, 250, 186, CafeUi.Ink);
        CafeUiAuthoring.Label(popup.transform, "아이템 조작", 20, 14, 210, 32, 22, CafeUi.Amber);
        inventory.actionPopup = popup.gameObject;
        inventory.actionLabels = new[]
        {
            CafeUiAuthoring.Label(popup.transform, "장착", 20, 52, 210, 39, 24),
            CafeUiAuthoring.Label(popup.transform, "이동", 20, 92, 210, 39, 24)
        };
        CafeUiAuthoring.Label(popup.transform, "E 확인 · Backspace 취소", 20, 144, 210, 28, 16, CafeUi.Muted);
        popup.gameObject.SetActive(false);
    }

    private static void PositionHudSlot(InventoryCell cell, float x, string title)
    {
        var rect = (RectTransform)cell.transform;
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.anchoredPosition = new Vector2(x, 128);
        CafeUiAuthoring.Label(rect, title, 0, -24, rect.sizeDelta.x, 24, 17,
            CafeUi.Paper, TextAnchor.MiddleCenter);
    }

    private static InventoryCell Slot(Transform parent, string name, float size, bool interactive)
    {
        var frame = CafeUiAuthoring.Panel(parent, name, 0, 0, size, size, CafeUi.Muted);
        var cell = frame.gameObject.AddComponent<InventoryCell>();
        cell.frame = frame;
        cell.interior = CafeUiAuthoring.Panel(frame.transform, "Interior", 0, 0, size, size, new Color32(24, 26, 42, 255)).rectTransform;
        Stretch(cell.interior);
        var inset = Vector2.one * InventoryCell.RestingBorderWidth;
        cell.interior.offsetMin = inset;
        cell.interior.offsetMax = -inset;
        cell.icon = CafeUiAuthoring.Panel(frame.transform, "Item Icon", size * .2f, 11, size * .6f, size - 42, Color.white);
        cell.icon.preserveAspect = true;
        cell.icon.enabled = false;
        cell.label = CafeUiAuthoring.Label(frame.transform, "", 4, size - 30, size - 8, 29,
            interactive ? 16 : 14, CafeUi.Paper, TextAnchor.MiddleCenter);
        cell.label.name = "Item Name";
        return cell;
    }

    public static void ConfigurePlayViewport(NightGame game)
    {
        game.mapCamera.rect = new Rect(0, 0, 1, 1);
        game.mapCamera.orthographicSize = Height / (2 * CafeWorld.PixelsPerTile);
        if (game.story == null) return;
        Stretch(game.story.darkness.rectTransform);
        var cinema = (RectTransform)game.story.cinema.transform;
        Stretch(cinema);
        game.story.cinemaFeed.rectTransform.anchoredPosition = new Vector2(555, -110);
        game.story.cinemaCaption.rectTransform.anchoredPosition = new Vector2(305, -630);
    }

    internal static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
