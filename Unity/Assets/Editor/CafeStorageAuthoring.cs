using System;
using System.Linq;
using NightCafe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CafeStorageAuthoring
{
    private const string InGame = "Assets/Scenes/InGame.unity";
    private const string Hud = "Assets/Prefabs/NightGameUI.prefab";
    private const string Supplied = "Assets/Art/Supplied/cafe-map/";
    private const string Furniture = "Assets/Art/furniture/";

    internal static void ConfigureInventoryArt(InventoryView inventory)
    {
        void Icon(InventoryItem item, string art) => inventory.icons[(int)item] = LoadArt(Supplied + art);
        Icon(InventoryItem.RuleBook, "01-guard-room/interactives/rulebook.png");
        Icon(InventoryItem.Eraser, "03-storage/interactives/chalk-eraser.png");
        Icon(InventoryItem.Extinguisher, "02-lobby/interactives/wall-extinguisher.png");
        Icon(InventoryItem.Net, "03-storage/interactives/folded-net.png");
        Icon(InventoryItem.Anchor, "03-storage/interactives/net-anchor-kit.png");
        Icon(InventoryItem.Badge, "04-staff-room/interactives/employee-badge-target.png");
        Icon(InventoryItem.VictimCup, "04-staff-room/interactives/employee-cup.png");
    }

    public static void InstallAndBuild()
    {
        var prefab = PrefabUtility.LoadPrefabContents(Hud);
        try
        {
            CafeInventoryAuthoring.ConfigureStorage(prefab.GetComponent<NightGameView>().inventory);
            PrefabUtility.SaveAsPrefabAsset(prefab, Hud);
        }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }

        var scene = EditorSceneManager.OpenScene(InGame);
        Apply(UnityEngine.Object.FindFirstObjectByType<NightGame>());
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        NightCafeBuild.ValidateRules();
        NightCafeBuild.BuildWindows();
    }

    internal static void Apply(NightGame game)
    {
        var existing = game.world.transform.Find("Item Storage");
        if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);
        var root = new GameObject("Item Storage").transform;
        root.SetParent(game.world.transform, false);
        var world = game.world;
        var tasks = UnityEngine.Object.FindFirstObjectByType<NightContent>();
        CafeInteractable Item(InteractionKind kind) => world.Interactables.First(item => item.kind == kind);
        CafeInteractable Story(StoryAction action, int index = 0) => game.story.Find(action, index);
        CafeInteractable IngredientSource(Ingredient ingredient) => world.Interactables.First(
            item => item.kind == InteractionKind.Ingredient && item.ingredient == ingredient);
        CafeStorage.Stock Stock(InventoryItem item, CafeInteractable source) => new() { item = item, source = source };

        var notebook = Item(InteractionKind.RuleBook);
        var milk = IngredientSource(Ingredient.Milk);
        var recipe = Item(InteractionKind.Recipe);
        var cup = tasks.cupPickup.GetComponent<CafeInteractable>();
        var eraser = tasks.eraserPickup.GetComponent<CafeInteractable>();
        var extinguisher = Story(StoryAction.Extinguisher);
        var anchor = Story(StoryAction.Anchor);
        var roster = Story(StoryAction.Roster);
        var accident = Story(StoryAction.Accident);
        var victimCup = Story(StoryAction.VictimCup);
        var storages = new[]
        {
            Place(root, "감시실 책상 서랍", notebook, Furniture + "crate-front.png", 1.12f, 0,
                Stock(InventoryItem.RuleBook, notebook), Stock(InventoryItem.Flashlight, world.FlashlightPickup)),
            Place(root, "카운터 냉장고", milk, Furniture + "locker-front.png", 1.45f, 1,
                Stock(InventoryItem.Milk, milk), Stock(InventoryItem.Cream, IngredientSource(Ingredient.Cream))),
            Place(root, "재료 선반", IngredientSource(Ingredient.Almond), Furniture + "shelf-front.png", 1.65f, 1,
                Stock(InventoryItem.Chocolate, IngredientSource(Ingredient.Chocolate)),
                Stock(InventoryItem.Almond, IngredientSource(Ingredient.Almond)),
                Stock(InventoryItem.Tapioca, IngredientSource(Ingredient.Tapioca))),
            Place(root, "홀 서비스 선반", recipe, Supplied + "05-counter/interactives/mocha-ingredients-and-recipe.png", 1.25f, 1,
                Stock(InventoryItem.Recipe, recipe)),
            Place(root, "컵·행주 선반", cup, Supplied + "05-counter/interactives/cup-rack-and-cloth.png", 1.45f, 2,
                Stock(InventoryItem.WaterCup, cup), Stock(InventoryItem.Cloth, tasks.clothPickup.GetComponent<CafeInteractable>())),
            Place(root, "칠판 도구함", eraser, Furniture + "crate-front.png", 1.1f, 3,
                Stock(InventoryItem.Eraser, eraser)),
            Place(root, "소화기 보관함", extinguisher, Supplied + "02-lobby/interactives/wall-extinguisher.png", .78f, 4,
                Stock(InventoryItem.Extinguisher, extinguisher)),
            Place(root, "포획 장비 선반", anchor, Supplied + "03-storage/furniture/storage-cabinet.png", 1.45f, 4,
                Stock(InventoryItem.Net, Story(StoryAction.Net)), Stock(InventoryItem.Anchor, anchor)),
            Place(root, "감시실 폐문서함", roster, Supplied + "03-storage/interactives/staff-roster-and-badges.png", 1.1f, 5,
                Stock(InventoryItem.Roster, roster)),
            Place(root, "시계 아래 서랍", accident, Supplied + "01-guard-room/interactives/incident_archive_station.png", 1.15f, 5,
                Stock(InventoryItem.Accident, accident)),
            Place(root, "직원 명찰 보관함", Story(StoryAction.Badge, 1), Furniture + "crate-front.png", 1.12f, 5,
                Stock(InventoryItem.Badge, Story(StoryAction.Badge)), Stock(InventoryItem.Badge, Story(StoryAction.Badge, 1)),
                Stock(InventoryItem.Badge, Story(StoryAction.Badge, 2))),
            Place(root, "직원 사물함", victimCup, Supplied + "04-staff-room/furniture/staff-lockers.png", 1.45f, 5,
                Stock(InventoryItem.VictimCup, victimCup))
        };

        var serialized = new SerializedObject(game);
        var property = serialized.FindProperty("storages");
        property.arraySize = storages.Length;
        for (int i = 0; i < storages.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = storages[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static CafeStorage Place(Transform root, string title, CafeInteractable anchor, string art, float width, int day,
        params CafeStorage.Stock[] stock)
    {
        var sprite = LoadArt(art);
        float height = width * sprite.bounds.size.y / sprite.bounds.size.x;
        Vector2 point = anchor.InteractionPoint;
        var marker = CafeWorldAuthoring.Shape(title, point, new Vector2(width, height), Color.white, 6, parent: root);
        marker.transform.position = point;
        marker.gameObject.layer = anchor.gameObject.layer;
        marker.sprite = sprite;
        marker.drawMode = SpriteDrawMode.Sliced;
        marker.size = new Vector2(width, height);
        var storage = marker.gameObject.AddComponent<CafeStorage>();
        storage.day = day;
        storage.stock = stock;
        storage.Interaction.kind = InteractionKind.Storage;
        storage.Interaction.title = title;
        storage.Interaction.ConfigureMarker(marker);

        var label = new GameObject("Nearby Label", typeof(RectTransform), typeof(Canvas));
        label.layer = marker.gameObject.layer;
        ((RectTransform)label.transform).sizeDelta = Vector2.zero;
        label.transform.SetParent(marker.transform, false);
        label.transform.localPosition = Vector3.up * (height * .5f + .26f);
        label.transform.localScale = Vector3.one / 64f;
        var canvas = label.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 28;
        float labelWidth = Mathf.Max(116, title.Length * 20 + 20);
        var badge = CafeUiAuthoring.Panel(label.transform, "Label Background", -labelWidth * .5f, -15, labelWidth, 30, CafeUi.Ink);
        var text = CafeUiAuthoring.Label(badge.transform, title, 4, 0, labelWidth - 8, 30, 18, CafeUi.Paper, TextAnchor.MiddleCenter);
        badge.gameObject.layer = text.gameObject.layer = label.layer;
        storage.nearbyLabel = label;
        label.SetActive(false);
        return storage;
    }

    private static Sprite LoadArt(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path)
        ?? throw new InvalidOperationException("Storage art is missing: " + path);
}
