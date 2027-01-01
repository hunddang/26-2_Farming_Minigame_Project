using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace NightCafe
{
    // Opt-in acceptance run uses the same interactions, input and scene transitions as play.
    public sealed class FoundationSmokeTest : MonoBehaviour
    {
        public NightGame game;
        private Keyboard keyboard;
        private readonly List<string> failures=new List<string>();
        private int checks;
        private float began;
        public static string OutputPath(string name)
        {
            string[] args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-testArtifacts");
            string path=index>=0 && index+1<args.Length?args[index+1]:Path.Combine(Application.persistentDataPath,"FoundationQA");
            Directory.CreateDirectory(path);return Path.Combine(path,name);
        }
        private void OnEnable()=>Application.logMessageReceived+=OnLog;
        private void OnDisable()=>Application.logMessageReceived-=OnLog;
        private void OnLog(string message,string trace,LogType type)
        {
            if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert) failures.Add(message+"\n"+trace);
        }
        private void Check(bool valid,string message)
        {
            checks++;if(!valid) failures.Add(message);
            File.WriteAllText(OutputPath("progress.txt"),$"Check {checks}: {message} — {(valid?"PASS":"FAIL")}\n"+string.Join("\n",failures));
        }
        private void Update()
        {
            if(began>0 && Time.realtimeSinceStartup-began>240) Finish("Timed out while running the five-night acceptance flow.");
        }
        private void Finish(string extra="")
        {
            if(extra.Length>0) failures.Add(extra);
            File.WriteAllText(OutputPath("player-smoke-test.txt"),failures.Count==0?$"PASS: {checks} five-night UI, physics, route, retry, puzzle, pursuit and ending checks.\n":string.Join("\n\n",failures));
            Application.Quit(failures.Count==0?0:1);
        }
        private CafeInteractable Item(InteractionKind kind)=>game.World.Interactables.First(i=>i.kind==kind && i.isActiveAndEnabled);
        private CafeInteractable Storage(string title) => game.World.Interactables.First(i =>
            i.kind == InteractionKind.Storage && i.title == title && i.isActiveAndEnabled);
        private CafeInteractable Task(NightAction action)=>game.World.Interactables.First(i=>i.nightAction==action && i.isActiveAndEnabled);
        private CafeInteractable Story(StoryAction action,int index=0)=>game.World.Interactables.First(i=>i.storyAction==action && i.taskIndex==index && i.isActiveAndEnabled);
        private void Use(StoryAction action,int index=0)=>game.Interact(Story(action,index));
        private void UseFromAccessTile(CafeInteractable item)
        {
            game.World.Player.Teleport(item.InteractionPoint);
            game.Interact(item);
        }
        private IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));yield return null;yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;yield return null;
        }
        private int FindSlot(InventoryItem item)
        {
            for (int slot = 0; slot < NightGame.InventoryCapacity; slot++)
                if (game.InventoryItemAt(slot) == item) return slot;
            return -1;
        }

        private IEnumerator FocusSlot(int target)
        {
            var view = game.view.inventory;
            int current = Array.FindIndex(view.cells, cell => cell.Focused);
            if (current < 0 && view.storagePanel.activeSelf)
            {
                int storageSlot = Array.FindIndex(view.storageCells, cell => cell.Focused);
                if (storageSlot >= 0)
                {
                    if (storageSlot < 4) yield return Tap(Key.DownArrow);
                    yield return Tap(Key.DownArrow);
                    current = storageSlot % 4;
                }
            }
            if (current < 0)
            {
                current = view.hand.Focused ? 4 : 7;
                yield return Tap(Key.UpArrow);
            }
            while (current / 4 != target / 4)
            {
                int step = target > current ? 4 : -4;
                yield return Tap(step > 0 ? Key.DownArrow : Key.UpArrow);
                current += step;
            }
            while (current != target)
            {
                int step = target > current ? 1 : -1;
                yield return Tap(step > 0 ? Key.RightArrow : Key.LeftArrow);
                current += step;
            }
        }

        private IEnumerator UseSlot(int index)
        {
            yield return FocusSlot(index);
            yield return Tap(Key.E);
            yield return Tap(Key.E);
        }

        private IEnumerator UnequipSlot(bool equipment)
        {
            yield return FocusSlot(equipment ? 7 : 4);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.E);
            yield return Tap(Key.E);
        }

        private IEnumerator MoveSlot(int source, int destination, bool cancel = false)
        {
            yield return FocusSlot(source);
            yield return Tap(Key.E);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.E);
            yield return FocusSlot(destination);
            yield return Tap(cancel ? Key.Backspace : Key.E);
        }
        private IEnumerator Equip(InventoryItem item)
        {
            if (game.HeldItem == item || game.EquippedItem == item) yield break;
            yield return Tap(Key.Tab);
            int slot = FindSlot(item);
            Check(slot >= 0, $"Collected {item} is in the inventory");
            if (slot >= 0) yield return UseSlot(slot);
            Check(game.HeldItem == item || game.EquippedItem == item, $"Keyboard equips {item}");
            yield return Tap(Key.Tab);
        }
        private IEnumerator ReadDocument(InventoryItem item)
        {
            var held = game.HeldItem;
            var equipped = game.EquippedItem;
            yield return Tap(Key.Tab);
            int slot = FindSlot(item);
            Check(slot >= 0, $"Collected {item} has an inventory cell");
            if (slot < 0) { yield return Tap(Key.Tab); yield break; }
            yield return UseSlot(slot);
            Check(!game.view.inventory.gameObject.activeSelf &&
                (game.view.reading.activeSelf || game.view.rules.activeSelf) &&
                game.InventoryItemAt(slot) == item && game.HeldItem == held && game.EquippedItem == equipped,
                $"Selecting {item} opens the document and leaves the inventory and equipped items in place");
        }
        private IEnumerator CheckNotebook()
        {
            yield return OpenStorage("감시실 책상 서랍");
            yield return Tap(Key.E);
            int slot = FindSlot(InventoryItem.RuleBook);
            Check(slot >= 0 && !game.view.rules.activeSelf, "Taking the notebook puts it in the bag");
            if (slot < 0) { yield return Tap(Key.Tab); yield break; }
            yield return UseSlot(slot);
            Check(game.view.rules.activeSelf, "The notebook can be read while using storage");
            yield return Tap(Key.Space);
            Check(game.view.rules.activeSelf, "Space leaves the rulebook open");
            yield return Tap(Key.E);
            Check(!game.view.rules.activeSelf && game.view.inventory.storagePanel.activeInHierarchy,
                "E closes the rulebook and reopens the same drawer");
            yield return Tap(Key.Tab);
            yield return ReadDocument(InventoryItem.RuleBook);
            yield return Tap(Key.E);
            Check(game.view.inventory.gameObject.activeSelf, "E returns from the document to the inventory");
            yield return Tap(Key.Tab);
        }
        private IEnumerator CheckFlashlightEquipment()
        {
            var pickup = game.World.FlashlightPickup;
            Check(pickup != null && pickup.isActiveAndEnabled && !game.story.darkness.enabled &&
                !game.World.Player.FlashlightOn, "Security is fully lit and the player starts without a flashlight");
            if (pickup == null) yield break;
            yield return Tap(Key.F);
            Check(!game.World.Player.FlashlightOn, "F does not turn on a flashlight the player has not equipped");
            yield return OpenStorage("감시실 책상 서랍");
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.E);
            Check(FindSlot(InventoryItem.Flashlight) >= 0 && !game.World.Player.FlashlightOn, "Taking the flashlight puts it in the bag");
            yield return Tap(Key.Tab);
            yield return Tap(Key.Tab);
            int slot = FindSlot(InventoryItem.Flashlight);
            Check(slot >= 0, "The flashlight has a grid slot");
            if (slot >= 0)
            {
                yield return MoveSlot(slot, 7);
                Check(game.InventoryItemAt(7) == InventoryItem.Flashlight, "The flashlight moves between grid slots");
                yield return UseSlot(7);
                Check(game.EquippedItem == InventoryItem.Flashlight && game.HeldItem == InventoryItem.None &&
                    game.InventoryItemAt(7) == InventoryItem.None && !game.World.Player.FlashlightOn &&
                    game.view.inventory.equipment.icon.enabled, "The first equip starts with the flashlight off");
                yield return Tap(Key.Tab);
                yield return Tap(Key.F);
                Check(game.World.Player.FlashlightOn, "F turns on the equipped flashlight");
                if (game.audioCues != null)
                    Check(game.audioCues.LastFlashlightCue == game.audioCues.flashlightOn, "F plays the supplied flashlight-on sound");
                yield return Tap(Key.Tab);
                yield return UnequipSlot(true);
                Check(game.EquippedItem == InventoryItem.None && game.InventoryItemAt(7) == InventoryItem.Flashlight &&
                    !game.World.Player.FlashlightOn, "Selecting the equipment HUD returns the flashlight and turns it off");
                if (game.audioCues != null)
                    Check(game.audioCues.LastFlashlightCue == game.audioCues.flashlightOff, "Unequipping a powered flashlight plays the off sound");
                yield return UseSlot(7);
                Check(!game.World.Player.FlashlightOn, "Equipping again after removing a powered flashlight starts off");
            }
            yield return Tap(Key.Tab);
            game.World.Player.Teleport(CafeWorld.RoomCenter(9));
            yield return null;
            yield return null;
            Check(game.story.darkness.enabled && game.story.darkness.material.GetFloat("_On") == 0,
                "The equipped flashlight stays off until F is pressed");
            yield return Tap(Key.F);
            Check(game.story.darkness.enabled && game.story.darkness.material.GetFloat("_On") == 1 &&
                game.story.darkness.material.GetVector("_DoorLamp").z == 1, "Lobby shows equipped light and the independent red door lamp");
            yield return Tap(Key.F);
            Check(game.story.darkness.material.GetFloat("_On") == 0 &&
                game.story.darkness.material.GetVector("_DoorLamp").z == 1, "Powering off leaves the red door lamp visible");
            yield return Tap(Key.F);
            game.World.Player.Teleport(CafeWorld.SecuritySpawn);
            yield return null;
            yield return null;
            Check(!game.story.darkness.enabled && game.World.Player.FlashlightOn, "Security lighting stays bright with the flashlight equipped");
        }

        private IEnumerator OpenStorage(string title)
        {
            var target = Storage(title);
            game.World.Player.Teleport(target.InteractionPoint);
            yield return null;
            yield return null;
            Check(game.CurrentTarget == target && target.GetComponent<CafeStorage>().nearbyLabel.activeInHierarchy,
                "The nearby storage can be selected and shows its name: " + title);
            yield return Tap(Key.E);
            Check(game.OpenStorageName == title && game.view.inventory.storagePanel.activeInHierarchy &&
                game.view.inventory.personalPanel.anchoredPosition.y < 0 && Time.timeScale == 0,
                "E opens storage above the personal bag and pauses the world: " + title);
        }

        private IEnumerator CollectFromStorage(string title, int count = 1, int column = 0)
        {
            UseFromAccessTile(Storage(title));
            for (int i = 0; i < column; i++) yield return Tap(Key.RightArrow);
            for (int i = 0; i < count; i++) yield return Tap(Key.E);
            yield return Tap(Key.Tab);
        }

        private IEnumerator CheckStorageTransfer()
        {
            yield return OpenStorage("카운터 냉장고");
            yield return Tap(Key.E);
            int slot = FindSlot(InventoryItem.Milk);
            Check(slot >= 0 && game.StorageItemAt(0) == InventoryItem.Cream && game.HeldItem == InventoryItem.None,
                "E transfers milk into the bag without equipping it");
            if (slot < 0) { yield return Tap(Key.Tab); yield break; }

            yield return FocusSlot(slot);
            yield return Tap(Key.E);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.DownArrow);
            Check(game.view.inventory.actionLabels[2].text.Contains("카운터 냉장고에 넣기"),
                "The item menu names the destination fixture");
            yield return Tap(Key.E);
            Check(!game.HasInInventory(InventoryItem.Milk) && game.StorageItemAt(1) == InventoryItem.Milk,
                "Depositing moves the milk from the bag to the fridge");
            yield return Tap(Key.Tab);
            UseFromAccessTile(Task(NightAction.Microwave));
            Check(!game.Session.MilkHeated && !game.InputBlocked, "Milk stored in the fridge cannot be heated at the microwave");
            yield return OpenStorage("카운터 냉장고");
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.E);
            Check(Enumerable.Range(0, NightGame.InventoryCapacity).Count(i => game.InventoryItemAt(i) == InventoryItem.Milk) == 1 &&
                game.StorageItemCount == 1, "Retrieving the deposited milk restores a single copy");
            yield return Tap(Key.Tab);
        }
        private IEnumerator CheckInventoryPause(Func<float> clock)
        {
            yield return Tap(Key.Tab);
            float time = Time.time, remaining = clock();
            var position = game.World.Player.PlanPosition;
            var cup = game.World.Cup.position;
            yield return Tap(Key.W);
            yield return new WaitForSecondsRealtime(.15f);
            Check(game.view.inventory.gameObject.activeInHierarchy && Time.timeScale == 0 && AudioListener.pause &&
                clock() == remaining && Time.time == time && game.World.Player.PlanPosition == position &&
                game.World.Cup.position == cup, $"Night {game.Day} inventory freezes time, world movement and audio");
            yield return Tap(Key.Escape);
            Check(game.view.pause.activeSelf && game.view.inventory.gameObject.activeSelf && clock() == remaining,
                "Escape pauses over inventory without closing it");
            yield return Tap(Key.Escape);
            Check(!game.view.pause.activeSelf && game.view.inventory.gameObject.activeSelf && clock() == remaining,
                "Resuming keeps the inventory open and frozen");
            yield return Tap(Key.Tab);
            yield return new WaitForSeconds(.1f);
            Check(!game.view.inventory.gameObject.activeSelf && Time.timeScale == 1 && !AudioListener.pause &&
                clock() < remaining, $"Night {game.Day} resumes after closing inventory");
        }

        private IEnumerator CheckPauseMenu()
        {
            var musicObject = new GameObject("QA Music");
            musicObject.SetActive(false);
            var musicClip = AudioClip.Create("QA Loop", 44100 * 2, 1, 44100, false);
            musicObject.AddComponent<NightAudio>().backgroundMusic = musicClip;
            musicObject.SetActive(true);
            var music = musicObject.GetComponents<AudioSource>().Single(source => source.clip == musicClip);
            yield return Tap(Key.Escape);
            float remaining = game.Session.Remaining;
            int sample = music.timeSamples;
            var position = game.World.Player.PlanPosition;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return new WaitForSecondsRealtime(.15f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Check(game.view.pause.activeSelf && Time.timeScale == 0 && AudioListener.pause &&
                game.Session.Remaining == remaining && game.World.Player.PlanPosition == position,
                "Escape pauses the night timer, movement and audio");
            Check(music.loop && music.ignoreListenerPause && music.isPlaying && music.timeSamples != sample,
                "The background music advances during the Escape pause");
            yield return Tap(Key.E);
            yield return new WaitForSeconds(.1f);
            Check(!game.view.pause.activeSelf && Time.timeScale == 1 && !AudioListener.pause &&
                game.Session.Remaining < remaining, "The pause menu's resume action restores play");
            Destroy(musicObject);
            Destroy(musicClip);
        }

        private IEnumerator CheckLobbyContinue()
        {
            yield return Tap(Key.Escape);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.E);
            yield return null;
            var title = FindFirstObjectByType<StartScreen>();
            bool available = title != null && title.CanContinue && CampaignProgress.SavedDay == 2;
            Check(available && Time.timeScale == 1 && !AudioListener.pause, "Pause returns to the title with night 2 saved");
            if (!available)
            {
                Finish("Cannot continue the campaign after leaving via the pause menu.");
                yield break;
            }
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.E);
            float deadline = Time.realtimeSinceStartup + 10;
            while (Time.realtimeSinceStartup < deadline)
            {
                var resumed = FindFirstObjectByType<NightGame>();
                if (resumed != null && resumed.Day == 2)
                {
                    game = resumed;
                    yield return null;
                    Check(game.Later.Phase == ShiftPhase.Surveillance && game.Later.Water == WaterState.None &&
                        CafeWorld.RoomLayer(game.World.Player.PlanPosition) == CafeWorld.SecurityRoomLayer,
                        "Continue opens night 2 in security with the incident reset");
                    yield break;
                }
                yield return null;
            }
            Finish("Continue failed to load night 2.");
        }
        private IEnumerator SprintTo(float coordinate, bool horizontal)
        {
            float Position() => horizontal ? game.World.Player.PlanPosition.x : game.World.Player.PlanPosition.y;
            float direction = Mathf.Sign(coordinate - Position());
            Key key = horizontal ? direction > 0 ? Key.D : Key.A : direction > 0 ? Key.W : Key.S;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key, Key.LeftShift));
            float deadline = Time.time + 3;
            while (direction * (coordinate - Position()) > .12f && !game.InputBlocked && Time.time < deadline)
                yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Check(Mathf.Abs(coordinate - Position()) < .48f, "Running reaches the next clear lane around the cabinet");
        }
        private IEnumerator CheckCorridorCollision(NightRoutes routes)
        {
            string room = CafeWorld.RoomNames[NightRoutes.PursuitCorridor - 8];
            var corridor = routes.routeObjects.transform.Find(room);
            var shelf = corridor.Find("Service cabinet A");
            var spriteBounds = shelf.GetComponent<SpriteRenderer>().bounds;
            var footprint = shelf.GetComponent<Collider2D>().bounds;
            var returnPosition = game.World.Player.PlanPosition;
            float left = spriteBounds.min.x - .65f;
            game.World.Player.Teleport(new Vector2(left, spriteBounds.center.y));
            yield return SprintTo(spriteBounds.max.x + .65f, true);

            game.World.Player.Teleport(new Vector2(left, footprint.center.y));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D, Key.LeftShift));
            yield return new WaitForSeconds(.45f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            float x = game.World.Player.PlanPosition.x;
            Check(x > left + .1f && x <= footprint.min.x - .25f,
                "The same shelf still blocks movement through its floor footprint");

            float floorEdge = corridor.Find("Rear wall facing").GetComponent<SpriteRenderer>().bounds.min.y;
            game.World.Player.Teleport(new Vector2(left, floorEdge - .7f));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
            yield return new WaitForSeconds(.45f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            float y = game.World.Player.PlanPosition.y;
            Check(y > floorEdge - .6f && y <= floorEdge - .25f,
                "Sprinting north stops at the visible rear wall, with the player's feet on the floor");
            game.World.Player.Teleport(returnPosition);
        }
        private IEnumerator CheckFurnitureSorting(NightRoutes routes)
        {
            var player = game.World.Player;
            var appearance = player.GetComponentInChildren<SpriteRenderer>();
            var returnPosition = player.PlanPosition;
            int standingOrder = appearance.sortingOrder;
            string room = CafeWorld.RoomNames[NightRoutes.PursuitCorridor - 8];
            var corridor = routes.routeObjects.transform.Find(room);
            var polygon = corridor.Find("Service cabinet B").GetComponent<PolygonCollider2D>();
            Check(polygon != null && polygon.pathCount == 1 && polygon.GetPath(0).Length == 4 && polygon.useDelaunayMesh,
                "Cabinet B keeps the four-point collider from Play Mode");

            var furniture = new[]
            {
                corridor.Find("Service cabinet A"), corridor.Find("Service cabinet B"), corridor.Find("Service cabinet C"),
                game.World.transform.Find("Storage/Furniture/Storage shelf"),
                game.World.transform.Find("Night Room/Furniture/Staff locker")
            };
            foreach (var item in furniture)
            {
                var footprint = item.GetComponent<Collider2D>().bounds;
                player.Teleport(new Vector2(footprint.center.x, footprint.max.y + .35f));
                yield return null;
                yield return null;
                var front = item.GetComponentsInChildren<SpriteRenderer>().Where(sprite => sprite.enabled).ToArray();
                Check(front.Any(sprite => sprite.bounds.Intersects(appearance.bounds)) &&
                    front.All(sprite => appearance.sortingOrder < sprite.sortingOrder),
                    $"Furniture draws over the player from behind: {item.name}");
            }

            var cabinet = furniture[0].GetComponent<Collider2D>().bounds;
            player.Teleport(new Vector2(cabinet.center.x, cabinet.min.y - .4f));
            yield return null;
            yield return null;
            Check(appearance.sortingOrder == standingOrder &&
                appearance.sortingOrder > furniture[0].GetComponent<SpriteRenderer>().sortingOrder,
                "The player is drawn in front when standing in front of cabinet A");
            player.Teleport(returnPosition);
            yield return null;
        }
        private void CheckRoomWalls(NightRoutes routes)
        {
            var walls = game.World.GetComponentsInChildren<SpriteRenderer>()
                .Concat(routes.routeObjects.GetComponentsInChildren<SpriteRenderer>())
                .Where(sprite => sprite.name == "Rear wall facing").ToArray();
            Check(walls.Length == CafeWorld.RoomNames.Length, "Every room has a rear wall facing");
            foreach (var facing in walls)
            {
                int room = facing.gameObject.layer;
                var bounds = facing.bounds;
                var blocker = facing.transform.parent.GetComponentsInChildren<BoxCollider2D>()
                    .Single(wall => wall.name == "Wall" && Mathf.Abs(wall.transform.position.y - bounds.max.y) < .005f);
                Check(Mathf.Abs(blocker.bounds.min.y - bounds.min.y) < .005f &&
                    blocker.bounds.min.x <= bounds.min.x && blocker.bounds.max.x >= bounds.max.x,
                    $"The rear wall covers the visible wall in room {room}");
            }
        }
        private IEnumerator Number(string value)
        {
            for (int index = 0; index < value.Length; index++)
            {
                int digit = value[index] - '0';
                for (int step = 0; step < Math.Min(digit, 10 - digit); step++)
                    yield return Tap(digit <= 5 ? Key.UpArrow : Key.DownArrow);
                if (index < value.Length - 1) yield return Tap(Key.RightArrow);
            }
            yield return Tap(Key.E);
        }

        public static Key[] FindDetourSolution(DetourPuzzle puzzle)
        {
            const int width = DetourPuzzle.Width;
            const int size = width * DetourPuzzle.Height;
            ulong walls = 0, goals = 0, bags = 0;
            int worker = 0;
            ulong Bit(int index) => 1UL << index;
            for (int index = 0; index < size; index++)
            {
                var cell = puzzle.CellAt(index % width, index / width);
                if (cell == DetourCell.Wall) walls |= Bit(index);
                if (cell is DetourCell.Goal or DetourCell.Delivered) goals |= Bit(index);
                if (cell is DetourCell.Bag or DetourCell.Delivered) bags |= Bit(index);
                if (cell == DetourCell.Worker) worker = index;
            }
            var offsets = new[] { -width, 1, width, -1 };
            var keys = new[] { Key.UpArrow, Key.RightArrow, Key.DownArrow, Key.LeftArrow };
            var queue = new Queue<(int worker, ulong bags)>();
            var previous = new Dictionary<(int, ulong), ((int, ulong) prior, Key key)>();
            var start = (worker, bags);
            queue.Enqueue(start);
            previous.Add(start, default);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (current.bags == goals)
                {
                    var solution = new List<Key>();
                    while (current != start)
                    {
                        var step = previous[current];
                        solution.Add(step.key);
                        current = step.prior;
                    }
                    solution.Reverse();
                    return solution.ToArray();
                }
                for (int direction = 0; direction < offsets.Length; direction++)
                {
                    int offset = offsets[direction];
                    int next = current.worker + offset;
                    if ((walls & Bit(next)) != 0) continue;
                    ulong moved = current.bags;
                    if ((moved & Bit(next)) != 0)
                    {
                        int destination = next + offset;
                        ulong bit = Bit(destination);
                        if (((walls | moved) & bit) != 0) continue;
                        bool corner = ((Bit(destination - width) | Bit(destination + width)) & walls) != 0 &&
                            ((Bit(destination - 1) | Bit(destination + 1)) & walls) != 0;
                        if (corner && (goals & bit) == 0) continue;
                        moved = (moved ^ Bit(next)) | bit;
                    }
                    var nextState = (next, moved);
                    if (previous.TryAdd(nextState, (current, keys[direction]))) queue.Enqueue(nextState);
                }
            }
            return null;
        }
        private IEnumerator Choose(int index)
        {
            for (int step = 0; step < index; step++) yield return Tap(Key.DownArrow);
            yield return Tap(Key.E);
        }
        private IEnumerator Ready()
        {
            float deadline=Time.realtimeSinceStartup+25;
            while(game!=null && game.StoryBusy && Time.realtimeSinceStartup<deadline) yield return null;
            yield return null;yield return null;
        }
        private IEnumerator Next(int day)
        {
            Check(CampaignProgress.SavedDay == day, $"Completing night {day - 1} saves night {day} before leaving the result screen");
            var previous=game;yield return Tap(Key.E);
            float deadline=Time.realtimeSinceStartup+10;
            while(Time.realtimeSinceStartup<deadline)
            {
                var next=FindFirstObjectByType<NightGame>();
                if(next!=null && next!=previous && next.Day==day)
                {
                    game=next;yield return null;yield return null;
                    Check(!game.World.Interactables.Any(item => item.kind == InteractionKind.RuleBook && item.gameObject.activeSelf),
                        $"The collected notebook stays off the security desk on night {day}");
                    yield return CheckInventoryPause(() => day switch
                    {
                        4 => game.Fourth.Remaining, 5 => game.Fifth.Remaining, _ => game.Later.Remaining
                    });
                    yield break;
                }
                yield return null;
            }
            Check(false,"Expected next night "+day);
        }
        private IEnumerator Shot(string name)
        {
            if (Application.isBatchMode && Application.isEditor) { yield return null; yield break; }
            yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(OutputPath(name+".png"));yield return null;
        }

        private IEnumerator CheckParkingAndCounter(NightRoutes routes)
        {
            var parking = routes.routeObjects.transform.Find(CafeWorld.RoomNames[16 - 8]);
            var divider = parking.Find("Parking divider planter").GetComponent<BoxCollider2D>();
            var upper = routes.portals[22].ArrivalPosition;
            var lower = routes.portals[24].ArrivalPosition;
            Check(Physics2D.LinecastAll(upper, lower).Any(hit => hit.collider == divider),
                "The parking divider blocks the direct route between both doors");
            float outside = divider.bounds.max.x + .7f;
            Check(!Physics2D.LinecastAll(new Vector2(outside, upper.y), new Vector2(outside, lower.y))
                .Any(hit => hit.collider == divider), "The parking aisle stays open around the end of the divider");
            Check(!routes.routeObjects.GetComponentsInChildren<SpriteRenderer>(true)
                .Any(sprite => sprite.name is "Floor Marker" or "Hazard Stripe"), "Both shortcut entrances and exits have no dashed marks");

            var sink = game.World.transform.Find("Counter/Furniture/Sink unit");
            var footprint = sink.GetComponent<BoxCollider2D>();
            var art = sink.GetComponent<SpriteRenderer>();
            Check(footprint.OverlapPoint(sink.position) && footprint.size == art.size && footprint.offset == Vector2.zero,
                "The whole sink blocks movement across its occupied cells");
            yield return null;
        }
        private IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);began=Time.realtimeSinceStartup;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard=InputSystem.AddDevice<Keyboard>();
            yield return new WaitForSeconds(0.5f);
            Check(Application.isEditor || (Screen.width==1920 && Screen.height==1080),"FHD window");
            Check(UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings==2,"The two scene entry points remain playable");
            Check(game.mapCamera.orthographic && game.feedCamera.orthographic,"2D cameras");
            Check(game.World.Player.GetComponent<Rigidbody2D>()!=null,"2D movement and collisions");
            if (game.audioCues != null)
            {
                var cues = game.audioCues;
                var clips = new[] { cues.bell, cues.door, cues.paper, cues.pickup, cues.flashlightOn, cues.flashlightOff,
                    cues.glitch, cues.clock, cues.walking, cues.microwave, cues.keyboard, cues.drowning };
                Check(clips.All(clip => clip != null && clip.length > 0), "All 12 supplied audio cues are decodable");
                Check(game.World.Player.idleSprite != null && game.World.Player.walkFrames.Length == 7 &&
                    game.World.Player.runFrames.Length == 7, "The supplied player idle, walk and run sprites are bound");
            }
            Check(game.view.inventory.cells.Length == 8 && game.mapCamera.rect == new Rect(0,0,1,1) &&
                game.view.transform.Find("Header") == null && game.view.transform.Find("Shift Record") == null &&
                game.view.transform.Find("Inventory") == null, "Full-screen play area and eight slots replace the marked HUD");
            var roomRoutes = FindFirstObjectByType<NightRoutes>();
            var securityExit = roomRoutes.portals.First(portal => portal.item.gameObject.layer == 8).item;
            UseFromAccessTile(securityExit);
            yield return null;
            Check(game.view.toast.text == "CCTV를 확인하자." && CafeWorld.RoomLayer(game.World.Player.PlanPosition) == 8,
                "Security departure requires checking CCTV");
            var monitor = Item(InteractionKind.Camera);
            game.World.Player.Teleport(monitor.InteractionPoint + Vector2.down * .65f);
            game.Interact(monitor);
            Check(!game.view.cctv.activeSelf, "The CCTV cannot be used from a neighboring tile");
            UseFromAccessTile(monitor);
            yield return Tap(Key.E);
            UseFromAccessTile(securityExit);
            yield return null;
            Check(game.view.toast.text == "손전등을 챙겨 나가자." && CafeWorld.RoomLayer(game.World.Player.PlanPosition) == 8,
                "Security departure also requires carrying the flashlight");
            yield return CheckFlashlightEquipment();
            yield return CheckNotebook();
            UseFromAccessTile(securityExit);
            Check(CafeWorld.RoomLayer(game.World.Player.PlanPosition) == 9,
                "Security departure succeeds after checking CCTV and taking the flashlight");
            game.World.Player.Teleport(CafeWorld.SecuritySpawn);
            yield return CheckCorridorCollision(roomRoutes);
            yield return CheckFurnitureSorting(roomRoutes);
            yield return CheckParkingAndCounter(roomRoutes);
            CheckRoomWalls(roomRoutes);
            Check(!game.World.GetComponentsInChildren<UnityEngine.UI.Text>(true)
                .Concat(roomRoutes.routeObjects.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                .Any(label => CafeWorld.RoomNames.Contains(label.text)), "Rooms and shortcuts show no world-space room captions");
            CheckReachability();
            game.World.Player.Teleport(monitor.InteractionPoint);yield return new WaitForSeconds(0.1f);
            Check(game.CurrentTarget!=null && game.CurrentTarget.kind==InteractionKind.Camera,"Security CCTV can be reached");
            yield return Tap(Key.E);yield return new WaitForSeconds(0.1f);
            Check(game.ActiveRoomCamera == game.roomCameras[CafeWorld.CameraChannel(8)], "CCTV opens on the security room");
            Check(game.view.cameraButtons.Length == 11 && game.view.cctv.GetComponentsInChildren<Transform>()
                .Any(item => item.name == "Desk Post-it"), "All map nodes and the desk Post-it are present on the monitor");
            Check(game.view.cameraButtons.Select(node => node.GetComponentInChildren<UnityEngine.UI.Text>().text)
                .SequenceEqual(CafeWorld.CameraRooms.Select(room => CafeWorld.RoomNames[room - 8])),
                "CCTV map labels show only room names");
            yield return Tap(Key.RightArrow);
            Check(game.ActiveRoomCamera == game.roomCameras[CafeWorld.CameraChannel(9)], "Right goes from security to the lobby");
            yield return Tap(Key.RightArrow);
            Check(game.ActiveRoomCamera == game.roomCameras[CafeWorld.CameraChannel(15)], "Right goes from the lobby to the counter corridor");
            game.SelectCamera(CafeWorld.CameraChannel(14));
            yield return Tap(Key.UpArrow);
            Check(game.ActiveRoomCamera == game.roomCameras[CafeWorld.CameraChannel(15)], "Up goes from the hall corridor to the counter corridor");
            yield return Tap(Key.RightArrow);
            Check(game.ActiveRoomCamera == game.roomCameras[CafeWorld.CameraChannel(13)], "Right goes from the counter corridor to the counter");
            yield return Tap(Key.DownArrow);
            Check(game.ActiveRoomCamera == game.roomCameras[CafeWorld.CameraChannel(16)], "Down goes from the counter to the parking lot");
            Check(game.view.feedTitle.text == CafeWorld.RoomNames[16 - 8], "The live camera title has no channel number");
            for(int i=0;i<CafeWorld.CameraRooms.Length;i++)
            {
                game.SelectCamera(i);yield return null;
                var selected = game.ActiveRoomCamera;
                Check(selected != null && selected.enabled && selected == game.roomCameras[i] &&
                    game.view.feedImage.texture == selected.targetTexture &&
                    CafeWorld.RoomLayer(selected.transform.position) == CafeWorld.CameraRooms[i] &&
                    game.roomCameras.Count(camera => camera.enabled) == 1, "Map button switches to the real room camera "+i);
            }
            var location=game.World.Player.PlanPosition;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.D));yield return new WaitForSeconds(0.15f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            Check(Vector2.Distance(location,game.World.Player.PlanPosition)<0.02f,"CCTV consumes movement input");
            game.SelectCamera(0);
            var cupRenderer = game.World.Cup.GetComponent<SpriteRenderer>();
            Sprite firstCupFrame = cupRenderer.sprite;
            yield return new WaitForSeconds(0.15f);
            Check(cupRenderer.sprite != firstCupFrame && Array.IndexOf(game.World.CupFrames, cupRenderer.sprite) >= 0,
                "The real CCTV renders the floating cup flipbook before the incident");
            yield return Shot("02-cafe-cctv");yield return Tap(Key.E);
            Check(game.roomCameras.All(camera => !camera.enabled) && !game.feedCamera.enabled && game.view.feedImage.texture==null,
                "CCTV closes without remote observation");
            yield return null;
            yield return Tap(Key.E);
            Check(game.ActiveRoomCamera == game.roomCameras[CafeWorld.CameraChannel(8)], "Reopening CCTV returns to the security room");
            game.CloseOverlay();
            game.World.Player.Teleport(CafeWorld.IncidentSpawn);yield return null;yield return null;
            Check(game.Session.Phase==ShiftPhase.Incident,"Hall entry begins the espresso incident");
            Check(game.view.shiftTimer.transform.parent.gameObject.activeInHierarchy && game.view.shiftTimer.text.Contains("남은 시간"),
                "The incident timer is visible in the field");
            yield return CheckPauseMenu();
            yield return CheckInventoryPause(() => game.Session.Remaining);
            yield return CheckStorageTransfer();
            game.World.Player.Teleport(CafeWorld.IncidentSpawn);
            var spillDeadline = Time.time + 3.6f;
            bool IsSpill() => Array.IndexOf(game.World.CupFrames, cupRenderer.sprite) >= 17 ||
                (game.World.CupSwingFrames != null && game.World.CupSwingFrames.Contains(cupRenderer.sprite));
            while (!IsSpill() && Time.time < spillDeadline)
                yield return null;
            Check(IsSpill(), "The supplied cup animation reaches its spilling frames in the hall");
            yield return Shot("02b-cup-spill");
            bool IngredientConsumed(Ingredient ingredient) =>
                !game.Session.Inventory[(int)ingredient] && game.Session.SelectedSlot == -1 &&
                game.HeldItem == InventoryItem.None && !game.view.inventory.hand.icon.enabled &&
                FindSlot(InventoryItem.Milk + (int)ingredient) < 0;
            game.Interact(Item(InteractionKind.Cup));
            Check(game.HeldItem == InventoryItem.None && game.Session.SelectedSlot == -1, "Pickup does not equip the ingredient");
            yield return Equip(InventoryItem.Milk);
            game.Interact(Item(InteractionKind.Cup));yield return new WaitForSeconds(0.9f);
            Check(game.Session.Mistakes == 1 && IngredientConsumed(Ingredient.Milk),
                "An ingredient poured in the wrong order disappears from the hand and the bag");
            yield return CollectFromStorage("재료 선반", column: 3);
            Check(game.World.Interactables.Single(item => item.kind == InteractionKind.Recipe).gameObject.activeSelf == false,
                "Taking the recipe removes the paper from the counter");
            yield return ReadDocument(InventoryItem.Recipe);
            float before=game.Session.Remaining;
            yield return new WaitForSeconds(0.15f);Check(game.Session.Remaining<before,"Document reading consumes the incident timer");game.CloseOverlay();
            game.World.Player.Teleport(new Vector2(8.5f,10.2f));yield return new WaitForSeconds(0.1f);
            yield return CollectFromStorage("카운터 냉장고");
            Check(game.Session.Inventory[(int)Ingredient.Milk] && !game.Session.MilkHeated, "The used milk can be replaced at the counter");
            UseFromAccessTile(Task(NightAction.Microwave));yield return new WaitForSeconds(game.Tuning.heatMilkSeconds+0.15f);
            Check(game.Session.MilkHeated && game.InventoryName(InventoryItem.Milk) == "데운 우유", "Heated milk has its own display name");
            yield return CollectFromStorage("재료 선반");
            yield return Tap(Key.Tab);
            int milkSlot = FindSlot(InventoryItem.Milk);
            int chocolateSlot = FindSlot(InventoryItem.Chocolate);
            Check(milkSlot >= 0 && chocolateSlot >= 0, "Both ingredients are represented by separate inventory cells");
            if (milkSlot >= 0 && chocolateSlot >= 0)
            {
                InventoryItem[] OtherItems() => Enumerable.Range(0, NightGame.InventoryCapacity)
                    .Select(game.InventoryItemAt).Where(item => item is not (InventoryItem.None or InventoryItem.Chocolate)).ToArray();
                var originalOrder = OtherItems();
                yield return MoveSlot(chocolateSlot, milkSlot);
                Check(game.InventoryItemAt(milkSlot) == InventoryItem.Chocolate &&
                    originalOrder.SequenceEqual(OtherItems()), "An occupied destination preserves the other items' order");
                yield return MoveSlot(milkSlot, 7);
                Check(game.InventoryItemAt(7) == InventoryItem.Chocolate && game.InventoryItemAt(milkSlot) == InventoryItem.None,
                    "Confirming an empty destination moves the selected item");
                yield return MoveSlot(7, 6, cancel: true);
                Check(game.InventoryItemAt(7) == InventoryItem.Chocolate && !game.view.inventory.actionPopup.activeSelf,
                    "Backspace cancels an inventory move");
                yield return UseSlot(7);
                Check(game.HeldItem == InventoryItem.Chocolate && game.InventoryItemAt(7) == InventoryItem.None &&
                    game.view.inventory.hand.icon.enabled && game.EquippedItem == InventoryItem.Flashlight,
                    "The hand slot and equipment slot hold separate items");
                yield return UnequipSlot(false);
                Check(game.HeldItem == InventoryItem.None && !game.view.inventory.hand.icon.enabled &&
                    game.InventoryItemAt(7) == InventoryItem.Chocolate, "Selecting the hand HUD returns the item to the bag");
                yield return UseSlot(7);
            }
            yield return Shot("02c-inventory");
            yield return Tap(Key.Tab);
            game.World.Player.Teleport(new Vector2(3,-6.3f));
            game.Interact(Item(InteractionKind.Cup));yield return new WaitForSeconds(0.9f);
            Check(game.Session.RecipeStep == 1 && IngredientConsumed(Ingredient.Chocolate),
                "Chocolate advances the recipe and disappears from the hand and the bag");
            yield return Equip(InventoryItem.Milk);
            yield return Tap(Key.E);
            yield return new WaitForSeconds(0.9f);
            Check(game.Session.Phase == ShiftPhase.Resolved && IngredientConsumed(Ingredient.Milk),
                "Pouring hot milk with E completes the recipe and clears the consumed item");
            yield return Shot("03-mocha-cleanup");yield return new WaitForSeconds(game.Tuning.cleanupSeconds+0.2f);
            game.World.Player.Teleport(CafeWorld.SecuritySpawn);yield return new WaitForSeconds(0.15f);
            Check(game.Phase==ShiftPhase.Complete,"Night one ends on return");yield return Next(2);
            Check(!game.World.GetComponentsInChildren<UnityEngine.UI.Text>()
                .Any(label => Enumerable.Range(0, 5).Any(index => label.text == GameTuning.IngredientName((Ingredient)index))) &&
                !game.view.inventory.hand.icon.enabled, "Night two starts with no night-one ingredient labels or held ingredient");
            yield return CheckLobbyContinue();
            if (game == null || game.Day != 2) yield break;
            yield return CollectFromStorage("감시실 책상 서랍", count: 2);
            yield return Equip(InventoryItem.Flashlight);
            yield return Tap(Key.F);

            var boardContent = FindFirstObjectByType<NightContent>();
            UseFromAccessTile(Item(InteractionKind.Camera));game.SelectCamera(CafeWorld.CameraChannel(9));yield return Shot("04-menu-cctv");
            Check(boardContent.menuSmear.activeInHierarchy && !boardContent.menuWriting.gameObject.activeInHierarchy && !boardContent.menuAnomaly.enabled,
                "Lobby CCTV shows only the unreadable red marks");
            yield return Tap(Key.E);
            game.World.Player.Teleport(boardContent.menuBoard.InteractionPoint);
            yield return new WaitForSeconds(0.15f);
            Check(game.World.Player.FlashlightOn && !game.Later.RestrictTurning && !boardContent.menuWriting.gameObject.activeInHierarchy,
                "Proximity with a lit flashlight leaves the lobby board and movement unchanged");
            yield return Tap(Key.E);
            Check(game.Later.RestrictTurning && boardContent.menuWriting.gameObject.activeInHierarchy,
                "E at the board reveals the text and starts the turning restriction");
            location=game.World.Player.PlanPosition;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.S));yield return new WaitForSeconds(0.15f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            Check(game.Later.RestrictTurning && Vector2.Distance(location,game.World.Player.PlanPosition)<0.03f,"Opposing direction keys cancel without reversing");
            game.FilterDirection(Vector2.up,Vector2.down);yield return new WaitForSeconds(1);
            Check(game.view.failure.activeSelf,"A 180-degree reversal shows failure");
            var previous=game;game.Retry();float retryDeadline=Time.realtimeSinceStartup+10;
            while(FindFirstObjectByType<NightGame>()==previous && Time.realtimeSinceStartup<retryDeadline)yield return null;
            game=FindFirstObjectByType<NightGame>();yield return null;yield return null;
            Check(game.Day==2 && game.Later.Water==WaterState.None,"Second night retry resets equipment");
            var noticeBoard = Task(NightAction.Menu);
            var wallBoard = game.World.transform.Find("Lobby/Floor & Walls/Lobby notice board");
            Check(wallBoard != null && noticeBoard.transform.position == wallBoard.position &&
                noticeBoard.transform.Find("Frame") == null && noticeBoard.transform.Find("Slate") == null,
                "The night-two interaction uses the wall board and has no separate slate");
            game.World.Player.Teleport(noticeBoard.InteractionPoint);
            yield return new WaitForSeconds(.1f);
            Check(game.CurrentTarget == noticeBoard, "The wall board can be reached with E from the lobby floor");
            yield return Tap(Key.E);

            yield return CollectFromStorage("컵·행주 선반", count: 2);
            yield return Equip(InventoryItem.Cloth);
            game.World.Player.Teleport(noticeBoard.InteractionPoint);
            yield return null;
            yield return Tap(Key.E);
            Check(game.Later.WipesLeft == 3, "Holding a dry cloth adds work when wiping");
            UseFromAccessTile(Task(NightAction.Sink));
            yield return Tap(Key.Tab);
            yield return UnequipSlot(false);
            int cup = FindSlot(InventoryItem.WaterCup);
            int cloth = FindSlot(InventoryItem.Cloth);
            Check(cup >= 0 && cloth >= 0, "The cold cup and dry cloth occupy separate slots");
            if (cup >= 0 && cloth >= 0)
            {
                yield return MoveSlot(cup, cloth);
                Check(!game.Later.WetCloth && game.InventoryItemAt(cloth) == InventoryItem.WaterCup &&
                    game.InventoryItemAt(cup) == InventoryItem.Cloth, "Dropping a cold cup on the cloth swaps the slots");
            }
            yield return Tap(Key.Tab);
            UseFromAccessTile(Task(NightAction.Warmer));
            Check(!game.Later.WetCloth && game.Later.WipesLeft == 3, "Interacting outside inventory does not combine supplies");

            yield return OpenStorage("컵·행주 선반");
            cup = FindSlot(InventoryItem.WaterCup);
            cloth = FindSlot(InventoryItem.Cloth);
            if (cup >= 0 && cloth >= 0) yield return MoveSlot(cloth, cup);
            Check(cup >= 0 && game.InventoryItemAt(cup) == InventoryItem.WetCloth &&
                FindSlot(InventoryItem.WaterCup) < 0 && FindSlot(InventoryItem.Cloth) < 0 &&
                game.view.inventory.cells[cup].icon.enabled,
                "The hot water and cloth combine while storage is open");
            yield return Tap(Key.Tab);
            game.World.Player.Teleport(noticeBoard.InteractionPoint);
            yield return null;
            yield return null;
            yield return Tap(Key.E);
            Check(game.Later.WipesLeft == 3, "The wet cloth must be held to wipe");
            yield return Equip(InventoryItem.WetCloth);
            for (int i = 0; i < 3; i++) yield return Tap(Key.E);
            Check(game.Phase == ShiftPhase.Resolved && !game.Later.RestrictTurning && game.HeldItem == InventoryItem.None &&
                FindSlot(InventoryItem.WetCloth) < 0, "The final wipe resolves the anomaly and clears the wet cloth");
            game.World.Player.Teleport(CafeWorld.SecuritySpawn);yield return new WaitForSeconds(0.15f);yield return Next(3);

            var routes=FindFirstObjectByType<NightRoutes>();var content=FindFirstObjectByType<NightContent>();
            yield return ReadDocument(InventoryItem.RuleBook);
            yield return Tap(Key.E);
            yield return Tap(Key.Tab);
            UseFromAccessTile(Item(InteractionKind.Camera));game.SelectCamera(CafeWorld.CameraChannel(14));yield return Shot("05-tentacle-cctv");game.CloseOverlay();
            game.World.Player.Teleport(routes.portals[11].ArrivalPosition);yield return new WaitForSeconds(0.1f);
            Check(game.CurrentTarget == routes.hallDoor, "The marked tentacle shortcut can be selected from the lobby");
            yield return Tap(Key.E);
            Check(CafeWorld.RoomLayer(game.World.Player.PlanPosition)==14,"Lobby portal enters the tentacle corridor");
            game.World.Player.Teleport(routes.tentacles[0].position + Vector3.up);
            float tentacleDeadline = Time.time + 4.1f;
            while (routes.TentacleHits == 0 && Time.time < tentacleDeadline) yield return null;
            Check(routes.TentacleHits == 1, "An extending tentacle hits the player at its visible position");
            game.World.Player.Teleport(new Vector2(49,0));yield return new WaitForSeconds(0.1f);
            game.Interact(routes.portals[12].item);yield return null;yield return null;
            Check(CafeWorld.RoomLayer(game.World.Player.PlanPosition)==10 && game.Phase==ShiftPhase.Incident,"Far corridor exit starts the hall encounter");
            game.World.Player.Teleport(routes.portals[7].ArrivalPosition);yield return new WaitForSeconds(0.1f);
            Check(game.CurrentTarget == routes.portals[6].item, "The marked pursuit shortcut can be selected from the lobby");
            yield return Tap(Key.E);
            Check(CafeWorld.RoomLayer(game.World.Player.PlanPosition) == 15 && routes.pursuer.gameObject.activeInHierarchy,
                "Entering the pursuit shortcut reveals the actual pursuer");
            Vector3 pursuerStart = routes.pursuer.position;
            yield return SprintTo(84.6f, true);
            yield return SprintTo(-2f, false);
            Check(Vector3.Distance(pursuerStart, routes.pursuer.position) > .4f, "The pursuer closes in during corridor traversal");
            yield return SprintTo(89.15f, true);
            yield return SprintTo(1.4f, false);
            yield return SprintTo(93.2f, true);
            yield return SprintTo(-2f, false);
            yield return SprintTo(98.65f, true);
            yield return SprintTo(0, false);
            yield return Tap(Key.E);
            Check(CafeWorld.RoomLayer(game.World.Player.PlanPosition)==13 && game.Phase==ShiftPhase.Incident,"Sprinting crosses the pursuit corridor into the separate counter");
            game.World.Player.Teleport(new Vector2(24.2f,4.1f));game.Interact(routes.detourDoor);
            before=game.Later.Remaining;yield return new WaitForSeconds(0.15f);
            Check(game.Later.Remaining<before && content.detourGrid.activeSelf,"Detour puzzle uses the same running night timer");
            yield return Tap(Key.E);
            Check(!content.detourGrid.activeInHierarchy && !game.InputBlocked, "E exits the detour puzzle");
            game.Interact(routes.detourDoor);
            yield return Shot("06-upper-detour");
            var solution = FindDetourSolution(routes.Puzzle);
            Check(solution != null && solution.Length >= 24, "The selected detour layout requires at least 24 directional moves");
            if (solution != null)
                foreach (var key in solution) yield return Tap(key);
            Check(routes.Puzzle.Solved && routes.portals.Skip(14).Take(4).All(link => link.item.isOpen),
                "One upper detour puzzle unlocks both sides of both doors");
            if(game.InputBlocked)game.CloseOverlay();
            foreach(var seat in content.seats)game.Interact(seat.chair);
            Check(game.Later.Warehouse && game.Phase==ShiftPhase.Incident,"All chairs start the second shadow encounter");
            yield return Shot("07-hall-shadow");
            yield return CollectFromStorage("칠판 도구함");
            game.World.Player.Teleport(new Vector2(18.5f,8.5f));
            float chalkDeadline=Time.time+6;while(!content.ChalkIdle && Time.time<chalkDeadline)yield return null;
            game.Interact(Task(NightAction.Board));game.Interact(Task(NightAction.Board));
            Check(game.Phase==ShiftPhase.Resolved,"Erasing during chalk pause and writing the closing notice resolves the warehouse");
            yield return Shot("08-warehouse");game.World.Player.Teleport(CafeWorld.SecuritySpawn);yield return new WaitForSeconds(0.15f);yield return Next(4);
            yield return TestFourth();yield return TestFifth();
            InputSystem.RemoveDevice(keyboard);Finish();
        }
        private IEnumerator TestFourth()
        {
            Check(game.Fourth!=null && game.Day==4,"Campaign advances into the fourth night");
            CheckReachability();
            UseFromAccessTile(Item(InteractionKind.Camera));game.SelectCamera(CafeWorld.CameraChannel(9));yield return Shot("09-fourth-leak-cctv");game.CloseOverlay();
            Check(game.Fourth.LeakObserved,"Lobby CCTV marks the leak as observed");
            game.World.Player.Teleport(new Vector2(-12,-7.1f));yield return new WaitForSeconds(0.1f);yield return Ready();
            Check(game.Fourth.Stage==HuntStage.FirstChase,"Observed leak triggers the first drop only once");
            var extinguisher = Storage("소화기 보관함");
            game.World.Player.Teleport(extinguisher.InteractionPoint + Vector2.down * .7f);
            game.story.hunter.position = game.World.Player.PlanPosition + game.World.Player.Facing * 2;
            yield return null; yield return null;
            Check(game.CurrentTarget == extinguisher, "The extinguisher is the nearest interaction during the first chase");
            yield return Tap(Key.E);
            yield return Tap(Key.E);
            yield return Tap(Key.Tab);
            Check(game.Fourth.HasExtinguisher && game.Fourth.Stage == HuntStage.FirstChase,
                "E picks up the extinguisher during the chase even with the hunter in front");
            game.story.hunter.position=game.World.Player.PlanPosition+game.World.Player.Facing*2;
            yield return Tap(Key.E);
            Check(game.Fourth.Stage==HuntStage.ReadNotes && game.Fourth.Charges==1,"Real E input suppresses the first chase and preserves one charge");
            yield return ReadDocument(InventoryItem.RuleBook);
            yield return Tap(Key.Space);
            Check(game.view.reading.activeSelf, "Space leaves the fourth-night document open");
            yield return Shot("10-fourth-note");
            yield return Tap(Key.E);
            Check(!game.view.reading.activeSelf && game.view.inventory.gameObject.activeSelf, "E returns to inventory after reading the fourth-night document");
            yield return Tap(Key.Tab);
            Check(game.Fourth.NotesRead,"The same notebook opens the equipment stage");
            game.World.Player.Teleport(new Vector2(18,7));
            yield return CollectFromStorage("포획 장비 선반", count: 2);
            Check(game.Fourth.HasNet && game.Fourth.HasAnchor && game.Fourth.Stage==HuntStage.Equipment,"Both required pieces are picked up in storage");
            game.World.Player.Teleport(new Vector2(-17,-5.5f));yield return new WaitForSeconds(0.1f);yield return Ready();
            Check(game.Fourth.Stage==HuntStage.SecondChase,"The first general room after storage starts the second chase");
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.D,Key.LeftShift));yield return new WaitForSeconds(0.87f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
            Check(game.Fourth.Stage==HuntStage.InstallTrap && game.Fourth.Charges==1,"Running across the escape boundary clears the second chase without a spray");
            game.World.Player.Teleport(new Vector2(3,-9));Use(StoryAction.Trap,10);yield return null;
            Check(game.Fourth.TrapRoom==10 && game.Fourth.Stage==HuntStage.Search,"A selected hall marker installs the trap");
            yield return Shot("11-fourth-trap");
            UseFromAccessTile(Item(InteractionKind.Camera));game.SelectCamera(CafeWorld.CameraChannel(9));
            Check(game.Fourth.SearchRoom==9,"CCTV locates and pins the hunter in the lobby");
            yield return Shot("12-fourth-search");game.CloseOverlay();
            game.World.Player.Teleport(new Vector2(-14,-10));yield return new WaitForSeconds(0.15f);
            Check(game.Fourth.Stage==HuntStage.ThirdChase,"Arriving at the observed room starts the lure");
            var routes = FindFirstObjectByType<NightRoutes>();
            game.World.Player.Teleport(routes.portals[11].ArrivalPosition);
            yield return null; yield return null;
            yield return Tap(Key.E);
            yield return new WaitForSeconds(.1f);
            Check(game.StoryBusy && game.story.cinemaFeed.gameObject.activeInHierarchy &&
                CafeWorld.RoomLayer(game.story.hunter.position) == NightRoutes.TentacleCorridor,
                "The real corridor and hunter appear in the fourth-night confrontation");
            yield return Ready();
            Check(game.Fourth.CorridorScenePlayed && CafeWorld.RoomLayer(game.World.Player.PlanPosition)==10,"Fixed monster confrontation restores control at the safe far exit");
            game.World.Player.Teleport(new Vector2(5,-8));game.story.hunter.position=game.story.trap.position;yield return new WaitForSeconds(0.1f);
            Check(game.Fourth.Stage==HuntStage.Captured && game.story.closedNet.activeSelf,"Entering the installed trap automatically closes the net");
            yield return Shot("13-fourth-captured");game.World.Player.Teleport(CafeWorld.SecuritySpawn);yield return new WaitForSeconds(0.15f);
            Check(game.Phase==ShiftPhase.Complete,"Captured monster and return complete night four");yield return Next(5);
        }
        private IEnumerator TestFifth()
        {
            Check(game.Fifth!=null && game.Day==5,"Campaign advances into the fifth night");
            UseFromAccessTile(Item(InteractionKind.Camera));
            Check(game.ActiveRoomCamera == game.roomCameras[CafeWorld.CameraChannel(8)] && !game.story.feedEffect.activeSelf,
                "Even during the fifth-night outage, CCTV opens on the live security room");
            game.SelectCamera(CafeWorld.CameraChannel(10));yield return Shot("14-fifth-blackout");
            Check(game.story.feedEffect.activeSelf,"Blackout is presented on the actual CCTV screen");
            yield return null;
            if (game.audioCues != null)
                Check(game.audioCues.GetComponents<AudioSource>().Any(s => s.clip == game.audioCues.glitch && s.isPlaying),
                    "Blackout plays the supplied static while CCTV is open");
            game.CloseOverlay();
            if (game.audioCues != null)
                Check(game.audioCues.GetComponents<AudioSource>().All(s => s.clip != game.audioCues.glitch || !s.isPlaying),
                    "Closing CCTV stops the static");
            UseFromAccessTile(Item(InteractionKind.Camera));
            yield return Tap(Key.RightArrow);
            Check(!game.story.feedEffect.activeSelf && game.ActiveRoomCamera == game.roomCameras[CafeWorld.CameraChannel(9)],
                "The four-channel outage leaves the other room cameras live");
            game.CloseOverlay();
            for(int i=0;i<4;i++)
            {
                var digit=Story(StoryAction.DarkCameraDigit,i);game.World.Player.Teleport((Vector2)digit.transform.position+Vector2.down*0.7f);Use(StoryAction.DarkCameraDigit,i);
            }
            game.World.Player.Teleport(new Vector2(18,-5.6f));Use(StoryAction.Computer);yield return Number("0000");
            Check(game.Fifth.Cracks==0 && game.Fifth.Stage==FinaleStage.Blackout,"Wrong introductory password does not cause cracks");
            Use(StoryAction.Computer);yield return Number(game.Tuning.cameraPassword);
            Check(game.Fifth.Stage==FinaleStage.Return,"Four digits in notebook rank order restore the cameras");
            game.World.Player.Teleport(CafeWorld.SecuritySpawn);yield return new WaitForSeconds(0.1f);yield return Ready();
            Check(game.Fifth.Frozen && game.Phase==ShiftPhase.Incident,"Returning freezes the clock instead of ending night five");
            float before=game.Fifth.Remaining;yield return new WaitForSeconds(0.15f);
            Check(game.Fifth.Remaining==before,"Frozen night has no hidden timer");
            var routes=FindFirstObjectByType<NightRoutes>();game.Interact(routes.portals[0].item);yield return null;
            Check(CafeWorld.RoomLayer(game.World.Player.PlanPosition)==8,"Security door is locked until its required clues are collected");
            yield return CollectFromStorage("감시실 폐문서함");
            yield return CollectFromStorage("시계 아래 서랍");
            Check(!game.Fifth.CanLeaveSecurity && !game.Fifth.RosterRead && !game.Fifth.AccidentRead,
                "Taking evidence does not mark it read");
            yield return ReadDocument(InventoryItem.Roster);
            game.CloseOverlay();
            yield return ReadDocument(InventoryItem.Accident);
            yield return Shot("15-original-accident");
            game.CloseOverlay();
            UseFromAccessTile(Item(InteractionKind.Camera));game.SelectCamera(3);yield return Shot("16-identity-cctv");game.CloseOverlay();
            Check(game.Fifth.CanLeaveSecurity,"Roster, accident record and identity CCTV unlock security");
            game.World.Player.Teleport(new Vector2(18,-7));Use(StoryAction.Identity);game.CloseOverlay();
            yield return CollectFromStorage("직원 명찰 보관함", column: 1);
            yield return Equip(InventoryItem.Badge);
            Use(StoryAction.Identity);Use(StoryAction.Identity);Use(StoryAction.Identity);
            yield return new WaitForSeconds(0.1f);yield return Ready();yield return new WaitForSeconds(game.Tuning.cinematicSeconds*4+0.2f);
            Check(game.Phase==ShiftPhase.Failed && game.view.failure.activeSelf,"Three wrong identity confirmations play the captured ending");
            yield return Shot("17-captured-ending");yield return Tap(Key.E);yield return new WaitForSeconds(0.1f);
            Check(game.Fifth.Cracks==0 && game.Fifth.CanLeaveSecurity && game.Fifth.IdentityInspected,"Retry keeps the acquired security evidence and identity inspection");
            yield return CollectFromStorage("직원 명찰 보관함");
            Check(game.Fifth.SelectedBadge == 0 && game.HeldItem == InventoryItem.Badge,
                "Selecting a different badge replaces the equipped badge");
            Use(StoryAction.Identity);yield return Ready();
            Check(game.Fifth.Identified,"The correct employee badge removes the borrowed identity");
            game.World.Player.Teleport(new Vector2(35,1.8f));yield return new WaitForSeconds(0.1f);yield return Ready();
            Check(game.Fifth.RepairRequestRead && game.Fifth.MachineVideoSeen,"Tentacle memory gives repair and original machine evidence");
            Use(StoryAction.WireCode);game.CloseOverlay();Use(StoryAction.Control);yield return Number(game.Tuning.controlPassword);
            Check(game.Fifth.ControlUnlocked,"The observed wire number opens the control box");
            Use(StoryAction.Control);yield return Choose(2);
            Check(!game.Fifth.TentaclesReleased && game.Fifth.Cracks==0,"Opening the release too early is feedback, not a confirmed wrong answer");
            Use(StoryAction.Control);yield return Choose(0);
            Use(StoryAction.Control);yield return Choose(1);
            Use(StoryAction.Control);yield return Choose(2);
            Check(game.Fifth.TentaclesReleased,"Power off, stopped indicator and emergency release resolve the tentacles");
            game.World.Player.Teleport(new Vector2(84,0));yield return new WaitForSeconds(0.1f);yield return Ready();
            Check(game.Fifth.PursuitVideoSeen,"The pursuit corridor replays the original escape route");
            Check(routes.pursuer.gameObject.activeInHierarchy && game.Fifth.Identified,
                "The harmless pursuer remains visible until its cause is resolved");
            game.World.Player.Teleport(new Vector2(18,-5.6f));Use(StoryAction.Computer);yield return Choose(0);game.CloseOverlay();
            Use(StoryAction.Computer);yield return Choose(1);
            Check(!game.Fifth.SmokeCleared && game.Fifth.Cracks==0,"Uncleared exhaust returns smoke without accumulating a mistake");
            Use(StoryAction.ExhaustBox);Use(StoryAction.Computer);yield return Choose(1);yield return Ready();
            Check(game.Fifth.SmokeCleared,"Physical box removal and outward fan control clear the pursuit cause");
            game.World.Player.Teleport(new Vector2(84, 0));yield return null;yield return null;
            Check(!routes.pursuer.gameObject.activeInHierarchy, "The pursuer disappears after ventilation actually clears the smoke");
            game.World.Player.Teleport(CafeWorld.SecuritySpawn);
            yield return Tap(Key.Tab);
            yield return UseSlot(FindSlot(InventoryItem.Accident));
            yield return Shot("18-record-cause");yield return Choose(1);
            yield return Number("1");yield return Shot("19-record-departure");yield return Choose(0);game.CloseOverlay();
            Check(game.Fifth.RecordCorrected && game.Fifth.HasNote,"Cause selection, numeric historical head count and departure status correct the record");
            yield return null;
            game.World.Player.Teleport(new Vector2(17,-8));
            yield return CollectFromStorage("직원 사물함");
            Use(StoryAction.CupTable);yield return Ready();
            Check(game.Fifth.Stage==FinaleStage.Escort,"The victim cup and name summon the spirit after both causes and record correction");
            yield return Shot("20-escort");
            game.World.Player.Teleport(new Vector2(23,-5));game.story.spirit.position=new Vector2(23.5f,-5);
            game.Interact(routes.portals[18].item);yield return null;
            Check(CafeWorld.RoomLayer(game.story.spirit.position)==12,"Opening an unsolved detour leaves the escort in the current room");game.CloseOverlay();
            game.World.Player.Teleport(new Vector2(16,-5));game.story.spirit.position=new Vector2(16.5f,-5);
            game.Interact(routes.portals[5].item);yield return null;
            Check(CafeWorld.RoomLayer(game.story.spirit.position)==9 && CafeWorld.RoomLayer(game.World.Player.PlanPosition)==9,"A completed room transition takes the illuminated escort along");
            game.World.Player.Teleport(new Vector2(71,0));game.story.spirit.position=new Vector2(71.2f,0);
            foreach(var t in game.story.spirit.GetComponentsInChildren<Transform>(true)) t.gameObject.layer=16;
            // Face toward the actual exit with the flashlight on, then remain inside.
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.D));yield return new WaitForSeconds(0.05f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
            if(!game.World.Player.FlashlightOn) yield return Tap(Key.F);
            Use(StoryAction.Exit);
            yield return new WaitForSeconds(.6f);
            float thresholdX = game.story.spirit.position.x;
            Check(thresholdX > 72 && thresholdX < 72.5f && !game.Fifth.SpiritPassed,
                "The spirit briefly stops inside the threshold before crossing");
            yield return new WaitForSeconds(.7f);
            Check(game.Fifth.SpiritPassed && game.Phase==ShiftPhase.Incident,"The illuminated spirit passes first while the player stays inside");
            yield return Shot("21-spirit-passed");Use(StoryAction.Departure);yield return new WaitForSeconds(0.1f);yield return Ready();
            yield return new WaitForSeconds(game.Tuning.cinematicSeconds*5+0.3f);
            Check(game.view.complete.activeInHierarchy && game.view.completeTitle.text == "모든 근무 완료" &&
                game.view.completeButtons[0].GetComponentInChildren<UnityEngine.UI.Text>().text == "로비로 돌아가기" &&
                !game.view.completeButtons[1].gameObject.activeSelf && CampaignProgress.SavedDay == 0,
                "The fifth-night cinematics finish on the all-days-complete panel with a return button");
            yield return Shot("22-campaign-complete");
            yield return Tap(Key.E);
            var title = FindFirstObjectByType<StartScreen>();
            Check(title != null && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Lobby" &&
                CampaignProgress.SavedDay == 0 && !title.CanContinue && Time.timeScale == 1 && !AudioListener.pause,
                "The completion panel's button returns to the title background and clears Continue");
            yield return Shot("23-returned-to-title");

            // Keep a QA-only fifth-night checkpoint for the relaunch process to verify.
            CampaignProgress.Save(CampaignProgress.LastDay);
        }
        private void CheckReachability()
        {
            Physics2D.SyncTransforms();
            var content=FindFirstObjectByType<NightContent>();
            var allItems=game.World.Interactables.Concat(game.story.huntTasks).Concat(game.story.finalTasks)
                .Concat(content.menuTasks).Concat(content.shadowTasks)
                .Concat(game.World.GetComponentsInChildren<CafeStorage>(true).Select(storage => storage.Interaction))
                .Distinct().ToArray();
            foreach(var item in allItems)
                Check(item.gameObject.layer==CafeWorld.RoomLayer(item.transform.position),"Interaction is rendered in its physical room: "+item.title);
            foreach(var portal in content.routes.portals)
                Check(Physics2D.OverlapCircleAll(portal.ArrivalPosition,0.32f).All(hit=>hit.isTrigger || hit.gameObject==game.World.Player.gameObject),"Door arrival avoids walls and furniture: "+portal.item.title);
            foreach(int room in Enumerable.Range(8,11))
            {
                var bounds=CafeWorld.Bounds(room);const float spacing=0.5f;
                var reached=new HashSet<Vector2Int>();var queue=new Queue<Vector2Int>();
                Vector2 Point(Vector2Int n)=>bounds.min+(Vector2)n*spacing;
                bool Free(Vector2 p)
                {
                    if(!bounds.Contains(p))return false;
                    return Physics2D.OverlapCircleAll(p,0.33f).All(hit=>hit.isTrigger || hit.gameObject==game.World.Player.gameObject);
                }
                Vector2Int start=default;bool found=false;
                for(int x=1;x<bounds.width/spacing && !found;x++)for(int y=1;y<bounds.height/spacing;y++)
                    if(Free(Point(new Vector2Int(x,y)))){start=new Vector2Int(x,y);found=true;break;}
                if(!found){Check(false,"No walkable seed for room "+room);continue;}
                reached.Add(start);queue.Enqueue(start);
                Vector2Int[] steps={Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right};
                while(queue.Count>0)
                {
                    var node=queue.Dequeue();
                    foreach(var d in steps){var next=node+d;if(!reached.Contains(next) && Free(Point(next))){reached.Add(next);queue.Enqueue(next);}}
                }
                foreach(var item in allItems.Where(i=>CafeWorld.RoomLayer(i.transform.position)==room))
                {
                    Vector2 target = item.InteractionPoint;
                    bool accessible=reached.Any(node=>
                    {
                        Vector2 point=Point(node);
                        return item.AllowsInteractionFrom(point) && Vector2.Distance(point,target)<game.Tuning.interactionDistance && Physics2D.LinecastAll(point,target)
                            .All(hit=>hit.collider.isTrigger || hit.collider.gameObject==game.World.Player.gameObject || hit.collider.gameObject==item.gameObject);
                    });
                    Check(accessible,"Reachable interaction in "+CafeWorld.RoomNames[room-8]+": "+item.title);
                }
            }
        }
    }
}
