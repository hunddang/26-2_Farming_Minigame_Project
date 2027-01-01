using System.Collections;
using UnityEngine;

namespace NightCafe
{
    public sealed partial class NightGame
    {
        private void UseHuntTask(CafeInteractable item)
        {
            switch (item.storyAction)
            {
                case StoryAction.Leak:
                    if (!Fourth.LeakObserved) { Toast("먼저 감시실에서 로비 카메라를 확인하자."); return; }
                    StartLeakEncounter();
                    break;
                case StoryAction.Extinguisher:
                    bool hadExtinguisher = Fourth.HasExtinguisher;
                    Fourth.CollectExtinguisher();
                    if (!hadExtinguisher && Fourth.HasExtinguisher) audioCues?.Play(audioCues.pickup);
                    Toast("소화기를 챙겼다. 가까이 다가오는 괴물을 향해 E로 분사한다."); break;
                case StoryAction.Net:
                case StoryAction.Anchor:
                    bool net = item.storyAction == StoryAction.Net;
                    bool hadGear = net ? Fourth.HasNet : Fourth.HasAnchor;
                    Fourth.Collect(net);
                    if (!hadGear && (net ? Fourth.HasNet : Fourth.HasAnchor)) audioCues?.Play(audioCues.pickup);
                    Toast(Fourth.NotesRead ? "창고의 포획 장비를 챙겼다." : "먼저 전임자의 노트를 확인하자."); break;
                case StoryAction.Trap:
                    if (Fourth.Stage == HuntStage.Search && Fourth.TrapRoom == item.taskIndex)
                    {
                        if (Fourth.Recover()) Toast("그물과 고정구를 회수했다. 다른 표식에 설치할 수 있다.");
                    }
                    else if (!HasInInventory(InventoryItem.Net) || !HasInInventory(InventoryItem.Anchor))
                        Toast("보관함에서 그물과 고정구를 꺼내야 한다.");
                    else if (Fourth.Install(item.taskIndex))
                    {
                        story.trap.position = item.transform.position; SetLayer(story.trap, item.taskIndex);
                        if (story.installedTrap != null)
                            story.installedTrap.sprite = story.installedTrapSprites[item.taskIndex - 9];
                        Speak(DialogueCue.Day4TrapSet, repeat: true);
                        Toast("감시실 CCTV에서 낙하자의 위치를 확인하세요.", 6);
                        int room = item.taskIndex == 9 ? 10 : 9;
                        story.hunter.position = CafeWorld.RoomCenter(room); SetLayer(story.hunter, room);
                        story.hunter.gameObject.SetActive(true);
                    }
                    break;
            }
        }
        private void UpdateHunt()
        {
            Vector2 player = World.Player.PlanPosition; int room = CafeWorld.RoomLayer(player);
            if (Fourth.Stage == HuntStage.Leak && Fourth.LeakObserved && room == 9 &&
                Vector2.Distance(player, story.Find(StoryAction.Leak).transform.position) < 1.35f)
            {
                StartLeakEncounter();
                return;
            }
            if (HasInInventory(InventoryItem.Net) && HasInInventory(InventoryItem.Anchor) && Fourth.StartSecond(room))
            {
                secondChaseStart = player;
                StartCoroutine(DropHunter("천장 안에서 빠른 발소리가 들렸다.\n장비를 놓치지 말고 방의 반대편이나 출구로 달려야 한다."));
                return;
            }
            if (Fourth.Stage == HuntStage.Search && Fourth.SearchRoom == room && Vector2.Distance(player, story.hunter.position) < 5)
            {
                if (Fourth.StartThird(room)) { monsterGrace = Time.time + 1.2f; Toast("낙하자가 고개를 돌렸다. 설치한 함정으로 유인하자."); }
            }
            if (TryCorridorConfrontation(room)) return;
            if (Fourth.Stage == HuntStage.SecondChase && (room != Fourth.TriggerRoom || Vector2.Distance(player, secondChaseStart) >= tuning.secondChaseDistance))
            {
                Fourth.EscapeSecond(); story.hunter.gameObject.SetActive(false);
                Toast("천장 안으로 물러났다. 노란 표식에 포획 장비를 설치할 수 있다.", 6);
            }
            if (Fourth.Chasing)
            {
                if (Time.time >= monsterGrace && room >= 8)
                {
                    if (CafeWorld.RoomLayer(story.hunter.position) != room)
                    {
                        if (room == 8 && Fourth.Stage == HuntStage.ThirdChase)
                        { Fourth.LoseMonster(); story.hunter.position=CafeWorld.RoomCenter(Fourth.TrapRoom==9?10:9); SetLayer(story.hunter,Fourth.TrapRoom==9?10:9); Toast("낙하자를 놓쳤다. CCTV에서 위치를 다시 확인하자."); return; }
                        story.hunter.position = InsideRoom(player - World.Player.Facing * 3.3f, room);
                        SetLayer(story.hunter, room); monsterGrace = Time.time + 0.6f;
                    }
                    else
                    {
                        Vector2 next = CafeNavigation.NextStep(story.hunter.position, player, room, World.Player.gameObject);
                        story.hunter.position = Vector2.MoveTowards(story.hunter.position, next, Time.deltaTime * tuning.ceilingMonsterSpeed);
                    }
                    if (Vector2.Distance(story.hunter.position, player) < 0.55f && !(Fourth.Stage==HuntStage.ThirdChase && room==Fourth.TrapRoom && Vector2.Distance(story.hunter.position,story.trap.position)<=1.1f)) Fourth.Fail("낙하자가 팔을 붙잡고 천장으로 끌어올렸다.");
                }
                if (Fourth.Stage == HuntStage.ThirdChase && Fourth.Capture(CafeWorld.RoomLayer(story.hunter.position), Vector2.Distance(story.hunter.position, story.trap.position)))
                {
                    story.closedNet.transform.position = story.trap.position; SetLayer(story.closedNet.transform, Fourth.TrapRoom);
                    story.closedNet.SetActive(true);
                    Speak(DialogueCue.Day4Captured);
                    Toast("감시실로 돌아가세요.", 6);
                }
            }
            if (room == 8) Fourth.Return();
            previousRoom = room;
        }
        private bool HunterInSprayRange()
        {
            Vector2 delta = (Vector2)story.hunter.position - World.Player.PlanPosition;
            return delta.magnitude <= tuning.sprayRange && Vector2.Dot(World.Player.Facing, delta.normalized) > 0.12f;
        }

        private void UseSpray()
        {
            if (Fourth == null || !Fourth.Chasing || !HasInInventory(InventoryItem.Extinguisher)) return;
            if (!Fourth.Spray(HunterInSprayRange())) { Toast("가까운 괴물의 정면을 향해야 한다. 분말은 소모되지 않았다."); return; }
            story.powder.transform.position = story.hunter.position; SetLayer(story.powder.transform, CafeWorld.RoomLayer(World.Player.PlanPosition));
            powderUntil = Time.time + 1.2f; story.powder.SetActive(true); story.hunter.gameObject.SetActive(false);
            sound.PlayOneShot(clatter, 0.35f);
            Speak(DialogueCue.Day4SpraySuccess, repeat: true);
            if (Fourth.Stage != HuntStage.ReadNotes)
            {
                Toast("노란 표식에 포획 장비를 설치할 수 있습니다.", 6);
                return;
            }
            string noteHint = ownsRuleBook
                ? "인벤토리에서 전임자의 노트를 선택하고 E로 읽으세요."
                : "감시실에서 전임자의 노트를 챙기세요.";
            Toast(noteHint, 6);
        }
        private void StartLeakEncounter()
        {
            if (!Fourth.StartFirst()) return;
            Speak(DialogueCue.Day4Leak);
            StartCoroutine(DropHunter(""));
        }
        private IEnumerator DropHunter(string message)
        {
            story.hunter.gameObject.SetActive(true);
            Vector2 basePosition = World.Player.PlanPosition + World.Player.Facing * 2.7f;
            var bounds = CafeWorld.Bounds(CafeWorld.RoomLayer(World.Player.PlanPosition));
            basePosition = new Vector2(Mathf.Clamp(basePosition.x, bounds.xMin + 0.8f, bounds.xMax - 0.8f), Mathf.Clamp(basePosition.y, bounds.yMin + 0.8f, bounds.yMax - 0.8f));
            story.hunter.position = basePosition + Vector2.up * 2; SetLayer(story.hunter, CafeWorld.RoomLayer(World.Player.PlanPosition));
            yield return Movie(message, tuning.cinematicSeconds, amount => story.hunter.position = basePosition + Vector2.up * (2 * (1 - amount)));
            monsterGrace = Time.time + 2;
        }
        private bool TryCorridorConfrontation(int room)
        {
            if (Day != 4 || !Fourth.Chasing || Fourth.CorridorScenePlayed || !NightRoutes.IsHazardCorridor(room))
                return false;
            Fourth.CorridorScene();
            StartCoroutine(MonsterConfrontation(room));
            return true;
        }

        private IEnumerator MonsterConfrontation(int room)
        {
            Vector2 entry = World.Player.PlanPosition;
            float direction = entry.x < CafeWorld.RoomCenter(room).x ? 1 : -1;
            bool tentacleFight = room == NightRoutes.TentacleCorridor;
            Transform opponent = Routes.pursuer;
            if (tentacleFight)
                foreach (var arm in Routes.tentacles)
                    if (opponent == Routes.pursuer || Mathf.Abs(arm.position.x - entry.x) < Mathf.Abs(opponent.position.x - entry.x))
                        opponent = arm;

            Vector2 opponentStart = opponent.position;
            Quaternion opponentRotation = opponent.rotation;
            Vector3 opponentScale = opponent.localScale;
            Vector2 contact = tentacleFight
                ? (Vector2)opponent.position + Vector2.up * 2.15f
                : InsideRoom(entry + Vector2.right * direction * 2.4f, room);
            Vector2 entranceSide = InsideRoom(contact - Vector2.right * direction * 1.8f, room);
            story.hunter.position = entranceSide;
            SetLayer(story.hunter, room);
            opponent.gameObject.SetActive(true);
            CafeWorld.ViewRoom(feedCamera, room);
            feedCamera.transform.position = new Vector3(contact.x, contact.y, -25);
            feedCamera.orthographicSize = 2.8f;
            yield return Movie("복도를 막던 괴물이 낙하자에게 달려들었다.\n서로 맞붙은 틈에 반대편 출구로 빠져나간다.", tuning.cinematicSeconds,
                amount =>
                {
                    float lunge = Mathf.Clamp01(amount * 3);
                    float recoil = Mathf.Sin(amount * 27) * 0.24f * lunge;
                    story.hunter.position = Vector2.Lerp(entranceSide, contact, lunge * 0.72f) + Vector2.right * recoil;
                    if (tentacleFight)
                    {
                        opponent.localScale = new Vector3(1, Mathf.Lerp(0.4f, 1.15f, lunge), 1);
                        opponent.rotation = Quaternion.Euler(0, 0, direction * (12 + recoil * 30));
                    }
                    else opponent.position = contact + Vector2.right * direction * (1 - lunge + recoil);
                }, cctv: true);
            opponent.position = opponentStart;
            opponent.rotation = opponentRotation;
            opponent.localScale = opponentScale;
            if (!tentacleFight) opponent.gameObject.SetActive(false);
            Routes.SkipCorridor(World.Player);
            previousRoom = CafeWorld.RoomLayer(World.Player.PlanPosition);
            story.hunter.position = InsideRoom(World.Player.PlanPosition - Vector2.right * 3, previousRoom);
            SetLayer(story.hunter, previousRoom); monsterGrace = Time.time + 2;
            if (Fourth.Stage == HuntStage.SecondChase) Fourth.EscapeSecond();
        }
        private void RefreshHuntObjects()
        {
            story.leak.SetActive(Fourth.Stage == HuntStage.Leak);
            if(Fourth.Stage==HuntStage.Leak)
            {
                int index=0;
                foreach(Transform drop in story.leak.transform)
                    if (drop.gameObject.activeSelf && drop.name == "Droplet")
                        drop.localPosition=new Vector2(Mathf.Sin(index)*0.4f,1.5f-Mathf.Repeat(pulseClock*1.6f+index++*0.3f,1.5f));
                if(Time.time>=clatterAt && (overlay==Overlay.Cctv && CafeWorld.CameraRooms[cameraIndex]==9 || Vector2.Distance(World.Player.PlanPosition,story.leak.transform.position)<9))
                { sound.PlayOneShot(scratch,0.35f);sound.PlayOneShot(clatter,0.15f);clatterAt=Time.time+2.5f; }
            }
            story.Find(StoryAction.Extinguisher).gameObject.SetActive(Fourth.Stage == HuntStage.FirstChase && !Fourth.HasExtinguisher);
            story.Find(StoryAction.Net).gameObject.SetActive(!Fourth.HasNet && Fourth.Stage == HuntStage.Equipment);
            story.Find(StoryAction.Anchor).gameObject.SetActive(!Fourth.HasAnchor && Fourth.Stage == HuntStage.Equipment);
            foreach (var marker in story.trapMarkers)
            {
                int room = marker.GetComponent<CafeInteractable>().taskIndex;
                marker.gameObject.SetActive(Fourth.Stage == HuntStage.InstallTrap || Fourth.Stage == HuntStage.Search && Fourth.TrapRoom == room);
                marker.localScale = Vector3.one * (1 + 0.12f * Mathf.Sin(Time.time * 3));
            }
            story.trap.gameObject.SetActive(Fourth.TrapRoom >= 0);
            if (Time.time > powderUntil) story.powder.SetActive(false);
            if (Fourth.Stage == HuntStage.ReadNotes || Fourth.Stage == HuntStage.Equipment || Fourth.Stage == HuntStage.InstallTrap)
                story.hunter.gameObject.SetActive(false);
        }
        private static Vector2 InsideRoom(Vector2 position, int room)
        {
            var bounds = CafeWorld.Bounds(room);
            return new Vector2(Mathf.Clamp(position.x,bounds.xMin+0.8f,bounds.xMax-0.8f),Mathf.Clamp(position.y,bounds.yMin+0.8f,bounds.yMax-0.8f));
        }
    }
}
