using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using NightCafe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Optional authoring utility. The saved scenes and prefabs run without this script.
public static class CafeSceneAuthoring
{
    private const string Art = "Assets/Art/NightCafe/";
    private const string PlayerArt = Art + "Player/";
    private const string Prefabs = "Assets/Prefabs/";
    internal const string StartControls = "↑↓ 선택    → 실행";
    internal const string StartHelp = "WASD     이동\n방향키     CCTV · 퍼즐 · 메뉴 선택\nE     조사 · 확정 · 문서/CCTV/우회문 닫기\nTab     인벤토리 열기 / 닫기\nBackspace     아이템 선택 및 입력 취소\nShift     달리기      F     장비한 손전등 전원\nR     우회문 퍼즐 초기화\nEsc     일시정지 / 이어하기";
    internal const string StartBack = "돌아가기  [←]";
    public static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + name + ".png");

    [MenuItem("Night Cafe/Rebuild Authored Scenes")]
    public static void RebuildScenes()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode before rebuilding scenes.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save your open scenes before rebuilding.");
        ImportSprites();
        CafeMapArt.ImportSprites();
        Directory.CreateDirectory(Prefabs);
        Directory.CreateDirectory("Assets/Data");
        Directory.CreateDirectory("Assets/Scenes");
        const string tuningPath = "Assets/Data/DayOneTuning.asset";
        var tuning = AssetDatabase.LoadAssetAtPath<GameTuning>(tuningPath);
        if (tuning == null) { tuning = ScriptableObject.CreateInstance<GameTuning>(); AssetDatabase.CreateAsset(tuning, tuningPath); }
        EditorUtility.SetDirty(tuning);
        string backup = Path.GetFullPath("../Artifacts/SceneBackups/" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(backup);
        foreach (string file in new[] { "Lobby", "InGame" })
            if (File.Exists("Assets/Scenes/" + file + ".unity")) File.Copy("Assets/Scenes/" + file + ".unity", Path.Combine(backup, file + ".unity"));
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = MakeCamera("Start Camera", 13, new Rect(0, 0, 1, 1), true);
        BuildStart();
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Lobby.unity");
        scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var world = BuildWorld();
        var hud = BuildHud();
        var game = new GameObject("Night Shift Controller").AddComponent<NightGame>();
        game.tuning = tuning; game.world = world; game.view = hud;
        var cameras = new GameObject("Cameras").transform;
        // URP preserves pixels outside a partial viewport. Clear the full display
        // first so closing an overlay cannot leave its last frame in those pixels.
        var background = MakeCamera("Screen Background Camera", 5, new Rect(0, 0, 1, 1), false);
        background.transform.SetParent(cameras);
        background.cullingMask = 0; background.depth = -1;
        background.allowHDR = false; background.allowMSAA = false;
        var playViewport = new Rect(0, 0, 1, 1);
        float playZoom = 1080f / (2 * CafeWorld.PixelsPerTile);
        game.mapCamera = MakeCamera("Map Camera", playZoom, playViewport, true);
        game.mapCamera.transform.SetParent(cameras);
        game.mapCamera.transform.position = new Vector3(world.Player.transform.position.x, world.Player.transform.position.y, -30);
        game.mapCamera.gameObject.AddComponent<PlayerFollowCamera>().world = world;
        game.mapCamera.cullingMask = CafeWorld.RoomMask(CafeWorld.SecuritySpawn);
        game.feedCamera = MakeCamera("Replay Camera", 7, new Rect(0, 0, 1, 1), false);
        game.feedCamera.depth = -2;
        game.feedCamera.transform.SetParent(cameras); game.feedCamera.enabled = false;
        var monitorCameras = new GameObject("Live Room Cameras").transform;
        monitorCameras.SetParent(cameras, false);
        game.roomCameras = new Camera[CafeWorld.CameraRooms.Length];
        for (int channel = 0; channel < game.roomCameras.Length; channel++)
        {
            int room = CafeWorld.CameraRooms[channel];
            var roomCamera = MakeCamera($"CAM {channel + 1:00} · {CafeWorld.RoomNames[room - 8]}", 5, new Rect(0, 0, 1, 1), false);
            roomCamera.transform.SetParent(monitorCameras, false);
            CafeWorld.ViewRoom(roomCamera, room);
            roomCamera.enabled = false;
            game.roomCameras[channel] = roomCamera;
        }
        game.sound = game.gameObject.AddComponent<AudioSource>(); game.sound.volume = 0.2f; game.sound.playOnAwake = false;
        NightCampaignAuthoring.Attach(game);
        CafeCctvAuthoring.DrawLinks(hud, UnityEngine.Object.FindFirstObjectByType<NightRoutes>().portals);
        NightStoryAuthoring.Attach(game);
        NightCafeSceneLayout.Organize(game);
        CafeInventoryAuthoring.ConfigurePlayViewport(game);
        NightCafeSceneLayout.ApplyLook(game.gameObject.scene.GetRootGameObjects());
        CafeMapArt.ApplyRoutes(UnityEngine.Object.FindFirstObjectByType<NightRoutes>());
        SuppliedArtAuthoring.Apply(game);
        CafeStorageAuthoring.Apply(game);
        CafeInteractionLayout.Apply(game);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/InGame.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Lobby.unity", true), new EditorBuildSettingsScene("Assets/Scenes/InGame.unity", true) };
        AssetDatabase.SaveAssets();
        ValidateScene(world, hud);
        EditorSceneManager.OpenScene("Assets/Scenes/Lobby.unity");
        Debug.Log("NIGHT_CAFE_AUTHORING_PASS: scenes, art sprites and prefabs serialized.");
    }

    internal static void ImportSprites()
    {
        AssetDatabase.Refresh();
        foreach (string file in Directory.GetFiles(Art, "*.png").Concat(Directory.GetFiles(PlayerArt, "*.png")))
        {
            string path = file.Replace('\\', '/');
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = path.StartsWith(PlayerArt, StringComparison.Ordinal) ? 256 : 64;
            importer.spriteBorder = Path.GetFileNameWithoutExtension(path) is "panel" or "button" or "button-selected" or "paper" ? new Vector4(6,6,6,6) : Vector4.zero;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
        }
    }

    private static Camera MakeCamera(string name, float size, Rect viewport, bool listener)
    {
        var camera = new GameObject(name, typeof(Camera)).GetComponent<Camera>();
        camera.orthographic = true; camera.orthographicSize = size;
        camera.transform.position = new Vector3(0, 0, -30);
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = CafeUi.Ink; camera.rect = viewport;
        if (listener) { camera.gameObject.AddComponent<AudioListener>(); camera.tag = "MainCamera"; }
        return camera;
    }

    private static GameObject SavePrefab(GameObject root, string name)
    {
        string path = Prefabs + name + ".prefab";
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, path, InteractionMode.AutomatedAction);
        return root;
    }

    private static Image ArtImage(Transform parent, string name, string asset, float x, float y, float width, float height)
    {
        var image = CafeUiAuthoring.Panel(parent, name, x, y, width, height, Color.white);
        image.sprite = Sprite(asset);
        return image;
    }

    private static void StyleUi(Transform root)
    {
        foreach (var image in root.GetComponentsInChildren<Image>(true))
        {
            if (image.sprite != null || image.rectTransform.sizeDelta.y < 10 || image.name.EndsWith("Overlay") || image.name.Contains("Flood")) continue;
            image.sprite = Sprite(image.GetComponent<Button>() != null ? "button" : "panel");
            image.type = Image.Type.Sliced;
            image.color = Color.white;
            if (image.GetComponent<Button>() != null)
            {
                var style = image.gameObject.AddComponent<CafeButtonStyle>();
                style.idleSprite = Sprite("button"); style.selectedSprite = Sprite("button-selected");
            }
        }
        root.GetComponent<CafeFont>().overrideFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/NanumGothic-Regular.ttf");
        root.GetComponent<CafeFont>().Refresh();
    }

    private static Transform Overlay(Transform root, string name, float width, float height, out GameObject panel)
    {
        var shade = CafeUiAuthoring.Panel(root, name + " Overlay", 0, 0, 1920, 1080, new Color(0.015f,0.03f,0.04f,0.9f));
        shade.raycastTarget = true; panel = shade.gameObject;
        return CafeUiAuthoring.Panel(shade.transform, name + " Panel", (1920-width)/2, (1080-height)/2, width, height, Color.white).transform;
    }

    private static CafeWorld BuildWorld()
    {
        var source = new CafeWorldAuthoring(true);
        var world = source.Root.gameObject.AddComponent<CafeWorld>();
        world.Cup = source.Cup; world.Flood = source.Flood; world.CoffeeDrops = source.CoffeeDrops;
        world.Player = source.Player; world.Interactables = source.Interactables;
        world.Player.transform.SetParent(world.transform, true);
        world.gameObject.AddComponent<CafeFont>();
        var groups = new Dictionary<int, Transform>();
        foreach (int layer in new[] { 0, 8, 9, 10, 11, 12, 13 })
        {
            string name = layer == 0 ? "Floor Plan" : new[] { "Security Room", "Lobby", "Cafe Hall", "Storage", "Night Room", "Counter" }[layer-8];
            var group = new GameObject(name).transform; group.SetParent(world.transform, false); groups[layer] = group;
        }
        var renderers = world.GetComponentsInChildren<SpriteRenderer>(true);
        foreach (var renderer in renderers)
        {
            string name = renderer.name;
            string key = null;
            if (name is "SECURITY" or "LOBBY" or "STORAGE" or "NIGHT ROOM" or "COUNTER") key = "floor-tile";
            if (name == "CAFE") key = "floor-wood";
            if (name == "Wall") key = "wall";
            if (name is "Bar counter" or "Back bar" or "Lobby bench") key = "counter";
            if (name is "Security desk" or "Staff desk") key = "desk";
            if (name is "Cafe table" or "Staff table") key = "table";
            if (name == "Chair") key = "chair";
            if (name is "Storage shelf" or "Storage cabinet" or "Staff locker") key = "shelf";
            if (name is "Sink unit" or "Register") key = "monitor";
            if (name == "Supply crates") key = "exhaust-crate";
            if (name == "Bed") key = "bed";
            if (name == "Plant") key = "plant";
            var item = renderer.GetComponent<CafeInteractable>();
            if (item != null)
            {
                key = item.kind switch {
                    InteractionKind.Camera => "monitor", InteractionKind.Note => "note", InteractionKind.RuleBook => "book",
                    InteractionKind.Recipe => "recipe", InteractionKind.Cup => "cup", InteractionKind.Door => "door",
                    InteractionKind.Ingredient => new[] { "milk","chocolate","almond","tapioca","cream" }[(int)item.ingredient],
                    InteractionKind.NightTask when item.nightAction==NightAction.Microwave => "monitor",
                    _ => "book" };
                if (item.kind == InteractionKind.Cup)
                    foreach (Transform child in item.transform) child.gameObject.SetActive(false);
                if (item.kind == InteractionKind.Door && renderer.size.y > renderer.size.x)
                {
                    var texture = new GameObject("Door artwork").AddComponent<SpriteRenderer>();
                    texture.transform.SetParent(item.transform, false);
                    texture.sprite = Sprite("door"); texture.drawMode = SpriteDrawMode.Sliced;
                    texture.size = new Vector2(renderer.size.y, renderer.size.x);
                    texture.transform.localRotation = Quaternion.Euler(0,0,90);
                    texture.sortingOrder = renderer.sortingOrder;
                    renderer.enabled = false;
                    item.ConfigureMarker(texture);
                    continue;
                }
            }
            if (key != null)
            {
                var size = renderer.size;
                renderer.sprite = Sprite(key); renderer.color = Color.white;
                renderer.drawMode = key.StartsWith("floor-") ? SpriteDrawMode.Tiled : SpriteDrawMode.Sliced;
                renderer.size = size;
                if (item != null) item.ConfigureMarker(renderer);
            }
            if (name is "Table runner" or "Planter" or "Edge" or "Floor seam") renderer.gameObject.SetActive(false);
        }
        ConfigureCup(world);
        // Serialize the player and common furniture as reusable nested prefabs.
        ConfigurePlayerAppearance(world.Player);
        SavePrefab(world.Player.gameObject, "NightPlayer");
        var table = renderers.First(r => r.name == "Cafe table");
        CafeMapArt.ApplyTable(table);
        SavePrefab(table.gameObject, "CafeTable");
        foreach (Transform child in world.transform.Cast<Transform>().ToArray())
        {
            if (groups.ContainsValue(child) || child == world.Player.transform) continue;
            int layer = child.gameObject.layer;
            child.SetParent(groups[groups.ContainsKey(layer) ? layer : 0], true);
        }
        NightCafeSceneLayout.OrganizeRooms(world);
        NightCafeSceneLayout.ApplyLook(new[] { world.gameObject });
        CafeMapArt.ApplyWorld(world);
        CafeLightingAuthoring.AddFlashlightPickup(world);
        world.GetComponent<CafeFont>().overrideFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/NanumGothic-Regular.ttf");
        world.GetComponent<CafeFont>().Refresh();
        SavePrefab(world.gameObject, "CafeWorld");
        return world;
    }

    internal static void ConfigurePlayerAppearance(NightPlayer player)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlayerArt + "human.png");
        if (sprite == null) throw new InvalidOperationException("The player appearance needs the imported human sprite.");

        Transform art = player.transform.Find("Appearance") ?? player.transform.Find("Head");
        if (art == null)
        {
            art = new GameObject("Appearance").transform;
            art.SetParent(player.transform, false);
        }
        art.name = "Appearance";
        var renderer = art.GetComponent<SpriteRenderer>();
        if (renderer == null) renderer = art.gameObject.AddComponent<SpriteRenderer>();
        renderer.drawMode = SpriteDrawMode.Simple;
        renderer.sprite = sprite;
        renderer.color = Color.white;
        renderer.sortingOrder = 9;
        const float appearanceScale = 1.3f;
        art.localScale = new Vector3(appearanceScale, appearanceScale, 1f);
        art.localPosition = Vector3.up * (sprite.bounds.extents.y * appearanceScale - .3f);
        var placeholder = player.GetComponent<SpriteRenderer>();
        if (placeholder != null) UnityEngine.Object.DestroyImmediate(placeholder);

        var serialized = new SerializedObject(player);
        serialized.FindProperty("appearance").objectReferenceValue = renderer;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    internal static void ConfigureCup(CafeWorld world)
    {
        var frames = AssetDatabase.LoadAllAssetsAtPath(Art + "FloatingCup/floating-cup.png")
            .OfType<Sprite>().OrderBy(frame => frame.name, StringComparer.Ordinal).ToArray();
        if (frames.Length != 23)
            throw new InvalidOperationException("Floating cup sprite sheet must contain all 23 frames.");

        world.CupFrames = frames;
        var renderer = world.Cup.GetComponent<SpriteRenderer>();
        Vector3 originalScale = world.Cup.localScale;
        renderer.drawMode = SpriteDrawMode.Simple;
        renderer.sprite = frames[0];
        world.Cup.localScale = originalScale;
    }

    private static void ValidateScene(CafeWorld world, NightGameView view)
    {
        if (world.Player == null || world.Cup == null || world.Flood == null || world.Interactables.Count(i => i.kind == InteractionKind.Ingredient) != 5)
            throw new InvalidOperationException("World references are incomplete.");
        if (view.inventory.cells.Length != NightGame.InventoryCapacity || view.cameraButtons.Length != CafeWorld.CameraRooms.Length || view.completeBody == null)
            throw new InvalidOperationException("UI references are incomplete.");
        foreach (var text in view.GetComponentsInChildren<Text>(true))
            if (text.font == null) throw new InvalidOperationException("Missing font: " + text.name);
    }

    private static void BuildStart()
    {
            var root = CafeUiAuthoring.Canvas("Start Screen UI", mouseEnabled: true).transform;
            root.gameObject.AddComponent<CafeFont>();
            var start = root.gameObject.AddComponent<StartScreen>();
            ArtImage(root, "Cafe illustration", "title-cafe", 0, 0, 1920, 1080);
            CafeUiAuthoring.Panel(root, "Menu background", 0, 0, 760, 1080, new Color(0.047f,0.086f,0.102f,0.3f));
            CafeUiAuthoring.Label(root, "NIGHT CAFÉ  /  FIELD NOTES", 86, 82, 650, 40, 23, CafeUi.Amber);
            CafeUiAuthoring.Label(root, "이상현상\n퇴마 기록", 80, 196, 700, 222, 80);
            CafeUiAuthoring.Label(root, "밤이 깊어지면, 규칙을 지키세요.", 87, 460, 650, 50, 29, CafeUi.Muted);
            CafeUiAuthoring.Label(root, "카메라로 관찰하고, 현장에서 답을 찾으세요.\n야간 근무 첫날 — 다섯 밤의 야간 근무", 87, 542, 650, 96, 23, CafeUi.Muted);
            start.buttons = new[] {
                CafeUiAuthoring.Button(root, "01     근무 시작", 87, 694, 590, 82, null),
                CafeUiAuthoring.Button(root, "03     조작 안내", 87, 796, 590, 70, null),
                CafeUiAuthoring.Button(root, "04     게임 종료", 87, 884, 590, 70, null) };
            CafeUiAuthoring.Label(root, StartControls, 87, 1002, 650, 40, 19, CafeUi.Muted);
            CafeUiAuthoring.Label(root, "CCTV NETWORK", 860, 104, 880, 46, 24, CafeUi.Green);
            CafeUiAuthoring.Label(root, "●  야간 모니터링", 1420, 104, 400, 46, 24, CafeUi.Amber, TextAnchor.UpperRight);
            CafeUiAuthoring.Panel(root, "Frame top", 828, 173, 1015, 2, CafeUi.Muted);
            CafeUiAuthoring.Panel(root, "Frame bottom", 828, 881, 1015, 2, CafeUi.Muted);
            CafeUiAuthoring.Label(root, "01  /  카페 · 첫 번째 밤", 860, 914, 920, 60, 28);
            CafeUiAuthoring.Label(root, "FIELD RECORD  001     /     NIGHT CAFÉ", 860, 991, 950, 42, 20, CafeUi.Muted);

            var shade = CafeUiAuthoring.Panel(root, "Help", 0, 0, 1920, 1080, new Color(0.02f, 0.04f, 0.05f, 0.96f));
            shade.raycastTarget = true; start.helpPanel = shade.gameObject;
            CafeUiAuthoring.Label(shade.transform, "근무 조작 안내", 400, 175, 1120, 80, 46, CafeUi.Amber);
            CafeUiAuthoring.Label(shade.transform, StartHelp, 400, 300, 1120, 430, 29);
            CafeUiAuthoring.Label(shade.transform, "규칙서와 메모를 읽는 동안에도 시간은 흐릅니다.\nTab 인벤토리와 Esc 일시정지 메뉴에서는 시간이 멈춥니다.", 400, 762, 1120, 90, 24, CafeUi.Muted);
            start.closeHelpButton = CafeUiAuthoring.Button(shade.transform, StartBack, 1060, 890, 460, 74, null);

            start.helpPanel.SetActive(false);
            StyleUi(root);
            NightCafeSceneLayout.OrganizeTitle(start);
            ConfigureContinueButton(start);
            NightCafeSceneLayout.ApplyLook(new[] { root.gameObject });
            start.buttons[0].GetComponent<CafeButtonStyle>().Select(true);
            SavePrefab(root.gameObject, "StartScreen");
    }

    public static void InstallContinueMenu()
    {
        const string path = Prefabs + "StartScreen.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            ConfigureContinueButton(root.GetComponent<StartScreen>());
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        NightCafeBuild.ValidateRules();
        NightCafeBuild.BuildWindows();
    }

    private static void ConfigureContinueButton(StartScreen start)
    {
        var navigation = start.transform.Find("Navigation");
        var button = navigation.Find("Continue")?.GetComponent<Button>();
        if (button == null)
        {
            button = CafeUiAuthoring.Button(navigation, "02     이어하기", 87, 745, 590, 62, null);
            button.name = "Continue";
            var style = button.gameObject.AddComponent<CafeButtonStyle>();
            style.idleSprite = Sprite("button");
            style.selectedSprite = Sprite("button-selected");
            style.Select(false);
            button.GetComponent<Image>().type = Image.Type.Sliced;
            var colors = button.colors;
            colors.disabledColor = new Color(.58f, .58f, .58f, .65f);
            button.colors = colors;
        }

        // Use four equal rows to leave the title, controls and background in place.
        var ordered = new[] { start.buttons[0], button, start.buttons[1], start.buttons[2] };
        string[] labels = { "01     근무 시작", "02     이어하기", "03     조작 안내", "04     게임 종료" };
        for (int i = 0; i < ordered.Length; i++)
        {
            var menuButton = ordered[i];
            var rect = (RectTransform)menuButton.transform;
            rect.anchoredPosition = new Vector2(87, -673 - i * 72);
            rect.sizeDelta = new Vector2(590, 62);
            var label = menuButton.GetComponentInChildren<Text>();
            label.rectTransform.sizeDelta = new Vector2(554, 62);
            label.text = labels[i];
        }
        var serialized = new SerializedObject(start);
        serialized.FindProperty("continueButton").objectReferenceValue = button;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static NightGameView BuildHud()
    {
        var canvas = CafeUiAuthoring.Canvas("Night Shift UI");
        var view = canvas.gameObject.AddComponent<NightGameView>();
        canvas.gameObject.AddComponent<CafeFont>();
        var root = canvas.transform;

        var feedback = CafeUiAuthoring.Rect(root, "Interaction Feedback", 0, 0, 1920, 1080);
        view.floodWarning = CafeUiAuthoring.Panel(feedback, "Flood tint", 0, 0, 1920, 1080, new Color(0.6f, 0.2f, 0.04f, 0));
        view.prompt = CafeUiAuthoring.Label(feedback, "", 450, 935, 1020, 50, 25, CafeUi.Amber, TextAnchor.MiddleCenter);
        view.toast = CafeUiAuthoring.Label(feedback, "", 260, 985, 1400, 62, 22, CafeUi.Paper, TextAnchor.MiddleCenter);
        var overlays = CafeUiAuthoring.Rect(root, "Overlays", 0, 0, 1920, 1080);
        view.rules = BuildRules(overlays, view);
        view.reading = BuildReading(overlays, view);
        view.cctv = BuildCCTV(overlays, view);
        view.pause = BuildPause(root, view);
        view.failure = BuildResult(overlays, view, false);
        view.complete = BuildResult(overlays, view, true);
        StyleUi(root);
        CafeInventoryAuthoring.Build(view);
        ConfigureShiftTimer(view);
        ConfigureDialogue(view);
        SavePrefab(canvas.gameObject, "NightGameUI");
        return view;
    }

    internal static void ConfigureShiftTimer(NightGameView view)
    {
        var plate = CafeUiAuthoring.Panel(view.transform, "Shift Timer", 0, 9, 272, 42, CafeUi.Ink);
        plate.rectTransform.anchorMin = plate.rectTransform.anchorMax = plate.rectTransform.pivot = new Vector2(.5f, 1);
        var canvas = plate.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 30;
        view.shiftTimer = CafeUiAuthoring.Label(plate.transform, "", 0, 0, 272, 42, 24, CafeUi.Paper, TextAnchor.MiddleCenter);
        plate.gameObject.SetActive(false);
    }

    internal static void ConfigureDialogue(NightGameView view)
    {
        view.dialogue = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/NightDialogue.json");
        var plate = CafeUiAuthoring.Panel(view.transform, "Dialogue Subtitle", 0, 0, 1240, 72, new Color32(16, 17, 31, 238));
        plate.rectTransform.anchorMin = plate.rectTransform.anchorMax = plate.rectTransform.pivot = new Vector2(.5f, 0);
        plate.rectTransform.anchoredPosition = new Vector2(0, 152);
        var canvas = plate.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 29;
        view.subtitle = CafeUiAuthoring.Label(plate.transform, "", 24, 6, 1192, 60, 24, CafeUi.Paper, TextAnchor.MiddleCenter);
        view.subtitle.name = "Spoken Line";
        view.subtitle.supportRichText = false;
        plate.gameObject.SetActive(false);
    }

        private static GameObject BuildRules(Transform root, NightGameView view)
        {
            var body = Overlay(root, "Rules", 1060, 800, out var panel);
            CafeUiAuthoring.Label(body, "STAFF ONLY  /  01", 64, 48, 900, 35, 21, CafeUi.Amber);
            CafeUiAuthoring.Label(body, "야간 근무 규칙서", 64, 110, 900, 65, 42);
            CafeUiAuthoring.Panel(body, "Rule divider", 64, 210, 932, 1, CafeUi.Muted);
            CafeUiAuthoring.Label(body, "01", 64, 260, 100, 50, 28, CafeUi.Amber);
            CafeUiAuthoring.Label(body, "에스프레소는 너무 써서 하늘을 난다.", 150, 260, 800, 70, 30);
            CafeUiAuthoring.Label(body, "02", 64, 380, 100, 50, 28, CafeUi.Amber);
            CafeUiAuthoring.Label(body, "카페모카는 너무 끈적해서 목이 막힌다.", 150, 380, 800, 70, 30);
            CafeUiAuthoring.Label(body, "관찰한 것을 기억할 것.\n레시피는 카페에 보관한다.", 64, 520, 900, 100, 23, CafeUi.Muted);
            CafeUiAuthoring.Label(body, "읽는 동안에도 사건은 계속됩니다.", 64, 676, 680, 40, 21, CafeUi.Amber);
            CafeUiAuthoring.Label(body, "E 덮기", 580, 714, 416, 60, 21, CafeUi.Muted, TextAnchor.MiddleRight);

            panel.SetActive(false);
            return panel;
        }
        private static GameObject BuildReading(Transform root, NightGameView view)
        {
            var body = Overlay(root, "Reading", 1060, 850, out var panel);
            CafeUiAuthoring.Label(body, "현장 기록", 64, 40, 900, 40, 21, CafeUi.Amber);
            view.readingTitle = CafeUiAuthoring.Label(body, "문서 제목", 64, 100, 932, 65, 38);
            view.readingBody = CafeUiAuthoring.Label(body, "문서 내용", 64, 200, 932, 550, 25);
            CafeUiAuthoring.Label(body, "E 닫기", 650, 770, 346, 60, 21, CafeUi.Muted, TextAnchor.MiddleRight);

            panel.SetActive(false);
            return panel;
        }
        private static GameObject BuildCCTV(Transform root, NightGameView view)
        {
            var body = Overlay(root, "CCTV", 1816, 976, out var panel);
            CafeCctvAuthoring.Build(body, view);
            panel.SetActive(false);
            return panel;
        }
        private static GameObject BuildPause(Transform root, NightGameView view)
        {
            var body = Overlay(root, "Pause", 760, 670, out var panel);

            CafeUiAuthoring.Label(body, "근무 일시정지", 60, 65, 640, 70, 40);
            CafeUiAuthoring.Label(body, "잠시 숨을 고릅니다.", 60, 153, 640, 50, 23, CafeUi.Muted);
            view.pauseButtons = new[] {
                CafeUiAuthoring.Button(body, "계속하기", 60, 260, 640, 76, null),
                CafeUiAuthoring.Button(body, "시작 화면으로", 60, 360, 640, 76, null),
                CafeUiAuthoring.Button(body, "게임 종료", 60, 460, 640, 76, null) };

            CafeUiAuthoring.Label(body, "↑↓ 선택 · E 확인 · Esc 계속", 60, 580, 640, 50, 21, CafeUi.Muted);

            panel.SetActive(false);
            return panel;
        }
        private static GameObject BuildResult(Transform root, NightGameView view, bool success)
        {
            var body = Overlay(root, success ? "Complete" : "Failure", 960, 750, out var panel);
            CafeUiAuthoring.Label(body, success ? "SHIFT COMPLETE  /  01" : "INCIDENT LOST  /  01", 60, 55, 840, 45, 25, success ? CafeUi.Green : CafeUi.Red);
            CafeUiAuthoring.Label(body, success ? "첫 번째 밤이 끝났다" : "커피가 가게를 삼켰다", 60, 142, 840, 80, 42);
            var resultBody = CafeUiAuthoring.Label(body, success ? "감시실 문을 닫자, 카페는 다시 조용해졌다.\n\n남은 시간  " + 180 + "초     /     잘못된 투입  " + 0 + "회" : "차오르는 커피 속에서 숨을 쉴 수 없다.\n\n사건 시작 시점부터 다시 시도할 수 있습니다.\n읽었던 규칙서와 레시피 기록은 유지됩니다.", 60, 260, 840, 180, 26, CafeUi.Muted);
            var menuButtons = success ? new[] {
                CafeUiAuthoring.Button(body, "시작 화면으로", 60, 500, 840, 76, null),
                CafeUiAuthoring.Button(body, "게임 종료", 60, 600, 840, 76, null) } : new[] {
                CafeUiAuthoring.Button(body, "사건부터 재도전", 60, 500, 840, 76, null),
                CafeUiAuthoring.Button(body, "시작 화면으로", 60, 600, 840, 76, null) };


            if (success) { view.completeButtons = menuButtons; view.completeBody = resultBody; }
            else view.failureButtons = menuButtons;
            CafeUiAuthoring.Label(body, "↑↓ 선택 · E 확인", 60, 695, 840, 36, 20, CafeUi.Muted);

            panel.SetActive(false);
            return panel;
        }
}
