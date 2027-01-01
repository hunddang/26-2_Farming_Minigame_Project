using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NightCafe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

internal static class SuppliedArtAuthoring
{
    private const string Root = "Assets/Art/Supplied/";
    private const string Maps = Root + "cafe-map/";
    private const string Furniture = "Assets/Art/furniture/";
    private const string Audio = "Assets/Audio/Team/";
    private static readonly string[] Rooms =
    {
        "01-guard-room", "02-lobby", "06-hall", "03-storage", "04-staff-room", "05-counter",
        "09-tentacle-corridor", "08-chase-corridor", "07-exterior", "10-upper-detour", "11-lower-detour"
    };
    private static readonly string[] Interiors = { "Security Room", "Lobby", "Cafe Hall", "Storage", "Night Room", "Counter" };
    private static readonly Dictionary<string, HashSet<string>> Usage = new();
    private static readonly Dictionary<string, MapLayer> Layers = new();

    [Serializable] private sealed class RoomPlan { public int[] floor_origin_px; public int[] grid_size_tiles; public MapLayer[] layers; }
    [Serializable] private sealed class MapLayer { public string id, file; public int[] top_left_px, size_px; public bool visible_default; }
    [Serializable] private sealed class CupPlan { public CupFrame[] frames; }
    [Serializable] private sealed class CupFrame { public string file; }

    [MenuItem("Night Cafe/Apply Supplied Art and Sound")]
    public static void Install()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode before applying the art.");
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/InGame.unity");
        var game = UnityEngine.Object.FindFirstObjectByType<NightGame>();
        Apply(game);
        CafeInteractionLayout.Apply(game);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"NIGHT_CAFE_ASSETS_PASS: {Usage.Count} visual source paths mapped.");
    }

    public static void Apply(NightGame game)
    {
        if (!Directory.Exists(Maps)) return;
        Usage.Clear();
        Layers.Clear();
        foreach (var folder in Rooms)
        {
            string dir = Maps + folder + "/";
            var plan = JsonUtility.FromJson<RoomPlan>(File.ReadAllText(dir + "room.json"));
            foreach (var layer in plan.layers) Layers[dir + layer.file] = layer;
        }
        ImportSprites();
        WireSound(game);
        var content = UnityEngine.Object.FindFirstObjectByType<NightContent>();
        var routes = content.routes;
        ApplyRooms(game, content, routes);
        ApplyPlayerAndCup(game.World);
        ApplyEvents(game, content, routes);
        PlaceSourceBoards(game, routes);
        foreach (var component in game.World.GetComponentsInChildren<Component>(true)
            .Where(c => c is Transform or SpriteRenderer or CafeWorld or NightPlayer))
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        foreach (var item in content.seats) PrefabUtility.RecordPrefabInstancePropertyModifications(item.chair.transform);
        EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
        var artifact = Directory.CreateDirectory("../Artifacts/AssetIntegration");
        File.WriteAllLines(Path.Combine(artifact.FullName, "design-usage.tsv"),
            Usage.OrderBy(pair => pair.Key).Select(pair => pair.Key + "\t" + string.Join(" / ", pair.Value.OrderBy(v => v))));
    }

    public static void ValidateAndBuild()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/InGame.unity");
        var game = UnityEngine.Object.FindFirstObjectByType<NightGame>();
        if (game.audioCues == null || game.World.CupFrames.Length != 23 ||
            game.World.Player.walkFrames.Length != 7 || game.World.Player.runFrames.Length != 7)
            throw new InvalidOperationException("Supplied art and sound must be installed before building.");
        EditorSceneManager.CloseScene(scene, true);
        NightCafeBuild.ValidateRules();
        NightCafeBuild.BuildWindows();
    }

    private static void ImportSprites()
    {
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string file in Directory.GetFiles(Root, "*.png", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                bool actor = path.Contains("/human_") || path.EndsWith("/human_side.png", StringComparison.Ordinal);
                float ppu = actor ? 93 : 32;
                if (importer.textureType == TextureImporterType.Sprite && importer.filterMode == FilterMode.Point &&
                    importer.spritePixelsPerUnit == ppu && importer.textureCompression == TextureImporterCompression.Uncompressed &&
                    !importer.mipmapEnabled) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = ppu;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteGenerateFallbackPhysicsShape = false;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
    }

    private static void WireSound(NightGame game)
    {
        var cues = game.GetComponent<NightAudio>() ?? game.gameObject.AddComponent<NightAudio>();
        AudioClip Clip(string name)
            => AssetDatabase.LoadAssetAtPath<AudioClip>(Audio + name + ".mp3") ??
               throw new InvalidOperationException("Missing team sound " + name);
        cues.bell = Clip("Bell");
        cues.door = Clip("Door");
        cues.paper = Clip("Paper");
        cues.pickup = Clip("Item pick-up");
        cues.flashlightOn = Clip("Flashlight-on");
        cues.flashlightOff = Clip("Flashlight-off");
        cues.glitch = Clip("Glitch");
        cues.clock = Clip("Fast clock");
        cues.walking = Clip("Walking");
        cues.microwave = Clip("Microwave");
        cues.keyboard = Clip("Keyboard");
        cues.drowning = Clip("Drowning");
        game.audioCues = cues;
    }

    private static void ApplyRooms(NightGame game, NightContent content, NightRoutes routes)
    {
        Transform world = game.World.transform;
        for (int i = 0; i < Rooms.Length; i++)
        {
            int room = i + 8;
            Transform structure = i < Interiors.Length
                ? world.Find(Interiors[i] + "/Floor & Walls")
                : routes.routeObjects.transform.Find(CafeWorld.RoomNames[i]);
            var floor = structure.Cast<Transform>().First(child =>
                child.name is "SECURITY" or "LOBBY" or "CAFE" or "STORAGE" or "NIGHT ROOM" or "COUNTER" or "Floor");
            string source = Layers.Keys.First(p => p.StartsWith(Maps + Rooms[i] + "/background/", StringComparison.Ordinal));
            var floorSprite = Sprite(Root + "Floors/" + Rooms[i].Substring(0, 2) + ".png");
            var renderer = floor.GetComponent<SpriteRenderer>();
            Vector2 size = renderer.size;
            renderer.sprite = floorSprite;
            renderer.size = size;
            Note(source, CafeWorld.RoomNames[i] + " 바닥 타일 추출");
            Note(source, CafeWorld.RoomNames[i] + " 벽면 설계도");
        }

        var security = world.Find("Security Room/Furniture");
        Use(security.Find("Security desk"), PathIn(8, "cctv_desk"));
        Use(game.story.securityChair, PathIn(8, "cctv_chair"));
        var lobby = world.Find("Lobby/Furniture");
        Use(lobby.Find("Lobby bench"), PathIn(9, "bench"));
        foreach (var plant in lobby.Cast<Transform>().Where(t => t.name == "Plant")) Use(plant, PathIn(9, "potted-plant"));
        var storage = world.Find("Storage/Furniture");
        var shelves = storage.Cast<Transform>().Where(t => t.name == "Storage shelf").OrderBy(t => t.position.x).ToArray();
        for (int i = 0; i < shelves.Length; i++) Use(shelves[i], PathIn(11, $"shelf-{i + 1}"));
        Use(storage.Find("Supply crates"), PathIn(11, "spare-carton"));
        Use(storage.Find("Storage cabinet"), PathIn(11, "storage-cabinet"));
        var staff = world.Find("Night Room/Furniture");
        Use(staff.Find("Bed"), PathIn(12, "staff-bed"));
        Use(staff.Find("Staff desk"), PathIn(12, "staff-desk"));
        Use(staff.Find("Staff table"), PathIn(12, "staff-table"));
        Use(staff.Find("Staff locker"), PathIn(12, "staff-lockers"));
        var counter = world.Find("Counter/Furniture");
        Use(counter.Find("Back bar"), PathIn(13, "rear-worktop"));
        Use(counter.Find("Bar counter"), PathIn(13, "front-counter"));
        Use(counter.Find("Sink unit"), PathIn(13, "stainless-sink"));
        Use(counter.Find("Register"), PathIn(13, "point-of-sale"), new Vector2(1.15f, .65f));
        var exterior = routes.routeObjects.transform.Find(CafeWorld.RoomNames[8]);
        Use(exterior.Find("Parked car A"), PathIn(16, "parked-car-1"));
        Use(exterior.Find("Parked car B"), PathIn(16, "parked-car-2"));
        Use(exterior.Find("Flower bed A"), PathIn(16, "flowerbed-1"));
        Use(exterior.Find("Flower bed B"), PathIn(16, "flowerbed-2"));
        Use(exterior.Find("Cafe exterior wall"), PathIn(16, "external-vent-face"), new Vector2(1.4f, .86f));

        var tables = content.seats.Select(seat => seat.table).Distinct()
            .OrderByDescending(table => Mathf.RoundToInt(table.position.y * 2)).ThenBy(table => table.position.x).ToArray();
        for (int i = 0; i < tables.Length; i++)
            Use(tables[i], PathIn(10, $"seat-{i + 1:00}-table"));
        for (int i = 0; i < content.seats.Length; i++)
        {
            var seat = content.seats[i];
            int number = Array.IndexOf(tables, seat.table) + 1;
            Use(seat.chair.transform, PathIn(10, $"seat-{number:00}-chair"));
            var renderer = seat.chair.GetComponent<SpriteRenderer>();
            renderer.flipX = seat.chair.transform.position.x > seat.table.position.x;
            seat.stackedSprite = Sprite(PathIn(10, $"seat-{number:00}-chair-stacked"), $"홀 {number}번 테이블의 3일차 정리 상태");
            content.seats[i] = seat;
        }

        var taskList = game.World.Interactables;
        Use(taskList.First(i => i.kind == InteractionKind.RuleBook).transform, PathIn(8, "rulebook"));
        Use(taskList.First(i => i.kind == InteractionKind.Recipe).transform, PathIn(13, "mocha-ingredients-and-recipe"));
        var camera = taskList.First(i => i.kind == InteractionKind.Camera);
        Use(camera.transform, PathIn(8, "cctv_housings"), new Vector2(2.55f, .85f));
        game.story.monitorOn = Sprite(PathIn(8, "cctv_feed_normal"), "감시실 CCTV 단말기 정상 상태");
        game.story.monitorOff = Sprite(PathIn(8, "cctv_feed_off"), "감시실 CCTV 단말기 5일차 신호 끊김");
        game.story.monitorDisplay = Display(camera.transform, "Monitor display", game.story.monitorOn, 8,
            camera.transform.position + new Vector3(0, .05f), new Vector2(1.82f, .56f), 7);
    }

    private static void ApplyPlayerAndCup(CafeWorld world)
    {
        Sprite[] Frames(string name) => Directory.GetFiles(Root + "Animation/" + name, "*.png")
            .OrderBy(path => path).Select(path => Sprite(path.Replace('\\', '/'))).ToArray();
        var player = world.Player;
        player.idleSprite = Sprite(Root + "character/human_side.png", "플레이어 대기 자세");
        player.walkFrames = Frames("human_walk");
        player.runFrames = Frames("human_side_run");
        var appearance = player.transform.Find("Appearance");
        appearance.GetComponent<SpriteRenderer>().sprite = player.idleSprite;
        appearance.localScale = Vector3.one;
        appearance.localPosition = Vector3.up * .41f;

        const string cups = Maps + "shared/cup/";
        var plan = JsonUtility.FromJson<CupPlan>(File.ReadAllText(cups + "animation.json"));
        world.CupFrames = plan.frames.Select(f => Sprite(cups + f.file,
            "1일차 홀의 컵 대기·정리 원본 시퀀스")).ToArray();
        world.CupFlowFrames = Frames("cup_flow");
        world.CupSwingFrames = Frames("cup_swing");
        var cup = world.Cup.GetComponent<SpriteRenderer>();
        cup.sprite = world.CupFrames[0];
        cup.drawMode = SpriteDrawMode.Sliced;
        cup.size = new Vector2(.52f, 1.83f);
    }

    private static void ApplyEvents(NightGame game, NightContent content, NightRoutes routes)
    {
        var story = game.story;
        SpriteRenderer Replace(NightAction action, string id, int room)
            => Use(content.menuTasks.Concat(content.shadowTasks).First(t => t.nightAction == action).transform, PathIn(room, id));
        Transform Find(StoryAction action, int index = 0) => story.Find(action, index).transform;

        var wallBoard = game.World.transform.Find("Lobby/Floor & Walls/Lobby notice board").GetComponent<SpriteRenderer>();
        Swap(wallBoard, PathIn(9, "menu-board"));
        content.menuSurface = wallBoard;
        content.menuAnomaly = Display(content.menuBoard.transform, "Team anomaly", Sprite(PathIn(9, "menu-board-anomaly"),
            "로비 게시판 2일차 얼룩 상태"), 9, wallBoard.transform.position, wallBoard.size, wallBoard.sortingOrder + 1);
        Replace(NightAction.EmptyCup, "cup-rack-and-cloth", 13);
        Replace(NightAction.Warmer, "cup-warmer", 13);
        // The full sink sprite is on the fixture. Keep the usable point separately highlighted.
        Replace(NightAction.Sink, "stainless-sink", 13);
        Replace(NightAction.Cloth, "cup-rack-and-cloth", 13);
        Replace(NightAction.Board, "chalk-board", 11);
        Replace(NightAction.Eraser, "chalk-eraser", 11);
        if (content.eraserPickup.transform.Find("Felt") is Transform felt) felt.gameObject.SetActive(false);
        content.chalkAtRest = Sprite(PathIn(11, "chalk-stick"), "3일차 창고의 분필 정지 상태");
        content.chalkInAir = Sprite(PathIn(11, "chalk-hovering"), "3일차 창고의 분필 필기 상태");
        Swap(content.chalk.GetComponent<SpriteRenderer>(), PathIn(11, "chalk-stick"));
        var notices = content.shadowTasks.Where(t => t.kind == InteractionKind.Inspect).ToArray();
        Use(notices.Single(t => t.gameObject.layer == 10).transform, PathIn(10, "closing-notice"));
        Use(notices.Single(t => t.gameObject.layer == 11).transform, PathIn(11, "closing-checklist"));
        HideSprites(content.shadow, "Eye");
        content.hallShadow = Display(content.shadowHead, "Hall shadow sprite",
            Sprite(PathIn(10, "first-shadow-candidate"), "3일차 홀 착석 그림자"), 10,
            content.shadow.position, new Vector2(.74f, .91f), 6);
        content.storageShadow = Display(content.shadow, "Storage shadow sprite",
            Sprite(PathIn(12, "employee-shadow"), "3일차 창고 그림자의 동일한 실루엣"), 11,
            content.shadow.position, new Vector2(.78f, 1.04f), 6);

        for (int i = 0; i < routes.tentacles.Length; i++)
        {
            var arm = routes.tentacles[i];
            HideSprites(arm);
            Display(arm, "Tentacle sprite", Sprite(PathIn(14, $"tentacle-active-{i + 1}"),
                $"촉수 복도 {i + 1}번 촉수의 신축 연출"), 14, arm.position + Vector3.up * 1.5f, new Vector2(.9f, 3.2f), 5);
            Swap(routes.tentacleWarnings[i], PathIn(14, $"hazard-trace-{i + 1}"));
        }
        HideSprites(routes.pursuer);
        Display(routes.pursuer, "Pursuer artwork", Sprite(Maps + "shared/characters/monster-reference.png",
            "추격 복도 추격자"), 15, routes.pursuer.position, new Vector2(2.25f, .9f), 7);
        routes.lowerHatch = PlanArt(routes.routeObjects.transform.Find(CafeWorld.RoomNames[10]), 18, PathIn(18, "inspection-hatch-closed"), 4);
        routes.openHatch = Sprite(PathIn(18, "inspection-hatch-open"), "하부 우회 퍼즐 해결 후 열린 점검구");

        Use(Find(StoryAction.Extinguisher), PathIn(9, "wall-extinguisher"));
        Use(Find(StoryAction.Net), PathIn(11, "folded-net"));
        Use(Find(StoryAction.Anchor), PathIn(11, "net-anchor-kit"));
        var leak = story.leak.transform;
        Display(leak, "Ceiling leak sprite", Sprite(PathIn(9, "ceiling-leak"), "4일차 로비 CCTV 천장 누수"),
            9, leak.position + Vector3.up * .5f, new Vector2(1.08f, 1.5f), 5);
        HideSprites(story.hunter);
        var hunterFrames = Directory.GetFiles(Root + "Animation/hall_monster_side", "*.png").OrderBy(p => p)
            .Select(p => Sprite(p.Replace('\\', '/'))).ToArray();
        var hunter = Display(story.hunter, "Ceiling hunter animation", hunterFrames[0], 9,
            story.hunter.position + Vector3.up * .28f, new Vector2(2.75f, 1f), 13);
        var sequence = hunter.GetComponent<SpriteSequence>() ?? hunter.gameObject.AddComponent<SpriteSequence>();
        sequence.frames = hunterFrames;
        sequence.faceToward = game.World.Player.transform;
        story.installedTrapSprites = Enumerable.Range(9, 5)
            .Select(room => Sprite(PathIn(room, "trap-installed"), $"4일차 {CafeWorld.RoomNames[room - 8]} 설치된 함정")).ToArray();
        story.installedTrap = Use(story.trap, PathIn(9, "trap-installed"), new Vector2(1.85f, 1.45f));
        foreach (var marker in story.trapMarkers)
            Use(marker, PathIn(marker.GetComponent<CafeInteractable>().taskIndex, "trap-marker"), new Vector2(1.45f, 1.2f));

        for (int index = 0; index < CafeWorld.BlackoutChannels; index++)
            Use(Find(StoryAction.DarkCameraDigit, index), PathIn(CafeWorld.CameraRooms[index], "cctv-number"));
        Use(Find(StoryAction.Computer), PathIn(12, "staff-terminal"));
        Use(Find(StoryAction.Roster), PathIn(11, "staff-roster-and-badges"));
        Use(Find(StoryAction.Accident), PathIn(8, "incident_archive_station"));
        Use(Find(StoryAction.Identity), PathIn(8, "day05_shadow"));
        Use(Find(StoryAction.CupTable), PathIn(12, "employee-cup"));
        Use(Find(StoryAction.VictimCup), PathIn(12, "employee-cup"));
        Use(Find(StoryAction.Departure), PathIn(10, "exit-confirmation-button"));
        for (int i = 0; i < 3; i++) Use(Find(StoryAction.Badge, i), PathIn(12, "employee-badge-target"));
        HideSprites(story.identity, "Bandaged left hand", "Artwork");
        HideSprites(story.spirit, "Bandage");
        story.spiritStaff = Sprite(PathIn(12, "employee-shadow"), "5일차 숙직실에서 부른 영혼");
        story.spiritHall = Sprite(PathIn(10, "spirit-e2"), "5일차 홀 동행 영혼");
        story.spiritExit = Sprite(PathIn(10, "spirit-e3"), "5일차 외부 퇴실 직전 영혼");
        story.spiritAfterExit = Sprite(PathIn(16, "doorway-spirit"), "5일차 외부 문턱을 지난 영혼");
        story.spiritDisplay = Display(story.spirit, "Escort sprite", story.spiritStaff, 12,
            story.spirit.position, new Vector2(.82f, 1f), 10);
        const string mask = Maps + "shared/effects/flashlight-mask.png";
        story.flashlightMask = AssetDatabase.LoadAssetAtPath<Texture2D>(mask);
        Note(mask, "플레이어 손전등 시야의 명암 마스크");
    }

    private static void PlaceSourceBoards(NightGame game, NightRoutes routes)
    {
        for (int index = 0; index < Rooms.Length; index++)
        {
            int room = index + 8;
            string folder = Maps + Rooms[index] + "/";
            var parent = index < Interiors.Length ? game.World.transform.Find(Interiors[index]) :
                routes.routeObjects.transform.Find(CafeWorld.RoomNames[index]);
            var group = parent.Find("Team design details") ?? new GameObject("Team design details").transform;
            group.SetParent(parent, false);
            group.gameObject.layer = room;

            foreach (var path in Layers.Keys.Where(p => p.StartsWith(folder, StringComparison.Ordinal) && !Usage.ContainsKey(p) &&
                Layers[p].visible_default && !p.Contains("/background/")).ToArray())
                PlanArt(group, room, path, path.Contains("shadow") ? -7 : 2);

            var plates = Directory.GetFiles(folder, "preview*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToList();
            plates.Add(Layers.Keys.First(p => p.StartsWith(folder + "background/", StringComparison.Ordinal)));
            int illustration = int.Parse(Rooms[index].Substring(0, 2));
            if (illustration <= 9)
                plates.Add(Directory.GetFiles("Assets/Art/maps", $"{illustration:00}_*.png").Single().Replace('\\', '/'));
            if (room == 8) plates.AddRange(new[] { PathIn(8, "player_reference_01"), PathIn(8, "player_reference_02") });
            if (room == 10) plates.Add(PathIn(10, "restless-chair-shadow"));
            if (room == 11) plates.AddRange(Directory.GetFiles(Furniture, "*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p));
            if (room == 12) plates.AddRange(Directory.GetFiles(Root + "character", "*_sheet.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p));
            if (room == 13) plates.AddRange(Directory.GetFiles(Root + "moving-object", "*_sheet.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p));
            if (room == 17) plates.Add(PathIn(13, "floating-cup"));
            plates.AddRange(Layers.Keys.Where(p => p.StartsWith(folder, StringComparison.Ordinal) && !Usage.ContainsKey(p) &&
                !Layers[p].visible_default && !plates.Contains(p)).OrderBy(p => p));
            float roomWidth = CafeWorld.Sizes[index].x;
            for (int i = 0; i < plates.Count; i++)
            {
                string path = plates[i];
                string title = path.StartsWith(folder, StringComparison.Ordinal) ? path.Substring(folder.Length) : Path.GetFileName(path);
                int columns = Mathf.Min(7, plates.Count);
                int row = i / columns;
                float y = row switch { 0 => .47f, 1 => CafeWorld.Sizes[index].y - .52f, _ => 1.31f };
                Vector2 position = CafeWorld.PlanPoint(room, .65f + (i % columns + .5f) * (roomWidth - 1.3f) / columns, y);
                var sprite = Sprite(path, $"{CafeWorld.RoomNames[index]} 벽면 자료 · {title}");
                FitCard(group, room, title, sprite, position, new Vector2(Mathf.Min(1.8f, (roomWidth - 1.4f) / columns - .05f), .72f));
            }
        }
        foreach (var pair in Layers)
            if (!Usage.ContainsKey(pair.Key)) throw new InvalidOperationException("Unplaced map asset " + pair.Key);
    }

    private static SpriteRenderer PlanArt(Transform parent, int room, string path, int order)
    {
        var layer = Layers[path];
        Vector2 position = CafeWorld.RoomCenter(room);
        var size = new Vector2(layer.size_px[0] / 32f, layer.size_px[1] / 32f);
        if (layer.top_left_px != null && layer.top_left_px.Length == 2)
        {
            var plan = JsonUtility.FromJson<RoomPlan>(File.ReadAllText(Maps + Rooms[room - 8] + "/room.json"));
            float x = (layer.top_left_px[0] - plan.floor_origin_px[0]) / 32f + size.x / 2;
            float y = (layer.top_left_px[1] - plan.floor_origin_px[1]) / 32f + size.y / 2;
            var bounds = CafeWorld.Bounds(room);
            position = CafeWorld.PlanPoint(room,
                Mathf.Clamp(x / plan.grid_size_tiles[0] * bounds.width, .3f, bounds.width - .3f),
                Mathf.Clamp(y / plan.grid_size_tiles[1] * bounds.height, .3f, bounds.height - .3f));
        }
        return Display(parent, layer.id, Sprite(path, $"{CafeWorld.RoomNames[room - 8]}의 {layer.id} 장식"), room, position, size, order);
    }

    private static void FitCard(Transform group, int room, string title, Sprite art, Vector2 position, Vector2 size)
    {
        Display(group, title + " frame", CafeSceneAuthoring.Sprite("pixel"), room, position, size + Vector2.one * .025f, 2)
            .color = new Color32(56, 62, 75, 255);
        var image = art.rect.size;
        var fit = image * Mathf.Min(size.x / image.x, size.y / image.y);
        Display(group, title, art, room, position, fit, 3);
    }

    private static string PathIn(int room, string id)
        => Layers.Keys.Single(path => path.StartsWith(Maps + Rooms[room - 8] + "/", StringComparison.Ordinal) && Layers[path].id == id);

    private static Sprite Sprite(string path, string use = null)
    {
        if (use != null) Note(path, use);
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().SingleOrDefault()
            ?? throw new InvalidOperationException("Missing supplied sprite " + path);
    }

    private static void Note(string path, string use)
    {
        if (!Usage.TryGetValue(path, out var places)) Usage.Add(path, places = new HashSet<string>());
        places.Add(use);
    }

    private static void HideSprites(Transform parent, params string[] keep)
    {
        foreach (var renderer in parent.GetComponentsInChildren<SpriteRenderer>(true))
            if (!keep.Contains(renderer.name)) renderer.enabled = false;
    }

    private static SpriteRenderer Use(Transform target, string path, Vector2? size = null)
    {
        if (target == null) throw new InvalidOperationException("Missing scene target for " + path);
        var renderer = target.GetComponentInChildren<SpriteRenderer>(true);
        return Swap(renderer, path, size);
    }

    private static SpriteRenderer Swap(SpriteRenderer renderer, string path, Vector2? size = null)
    {
        var name = renderer.GetComponentInParent<CafeInteractable>()?.title ?? renderer.name;
        int room = renderer.gameObject.layer;
        Vector2 originalSize = renderer.drawMode == SpriteDrawMode.Simple ? (Vector2)renderer.sprite.bounds.size : renderer.size;
        renderer.sprite = Sprite(path, $"{CafeWorld.RoomNames[Mathf.Clamp(room - 8, 0, 10)]} · {name}");
        renderer.drawMode = SpriteDrawMode.Sliced;
        renderer.size = size ?? originalSize;
        renderer.color = Color.white;
        renderer.enabled = true;
        return renderer;
    }

    private static SpriteRenderer Display(Transform parent, string name, Sprite sprite, int room, Vector2 position, Vector2 size, int order)
    {
        var child = parent.Find(name) ?? new GameObject(name, typeof(SpriteRenderer)).transform;
        child.SetParent(parent, true);
        child.gameObject.layer = room;
        child.position = position;
        var renderer = child.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.drawMode = SpriteDrawMode.Sliced;
        renderer.size = size;
        renderer.sortingOrder = order;
        renderer.enabled = true;
        return renderer;
    }
}
