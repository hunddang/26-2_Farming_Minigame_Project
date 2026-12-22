using System.Collections.Generic;
using UnityEngine;

namespace NightCafe
{
    public sealed class CafeWorld : MonoBehaviour
    {
        public List<CafeInteractable> Interactables = new List<CafeInteractable>();
        public Transform Root => transform;
        public Transform Cup;
        public Sprite[] CupFrames;
        public Sprite[] CupFlowFrames, CupSwingFrames;
        public SpriteRenderer Flood;
        public Transform[] CoffeeDrops;
        public NightPlayer Player;
        public CafeInteractable FlashlightPickup;
        public Vector3 CupOrigin => cupOrigin;
        private Vector3 cupOrigin;
        private SpriteRenderer cupRenderer;

        private void Awake()
        {
            cupOrigin = Cup.position;
            cupRenderer = Cup.GetComponent<SpriteRenderer>();
        }

        public bool PlayCupFrame(float elapsed, ShiftPhase phase)
        {
            if (CupFrames == null || CupFrames.Length == 0 || cupRenderer == null) return false;

            int frame = Mathf.FloorToInt(elapsed * 10);
            int startLength = CupFlowFrames?.Length ?? 0;
            Sprite sprite = phase switch
            {
                ShiftPhase.Surveillance => CupFrames[frame % Mathf.Min(6, CupFrames.Length)],
                ShiftPhase.Incident when frame < startLength => CupFlowFrames[frame],
                ShiftPhase.Incident when frame < startLength + CupFrames.Length => CupFrames[frame - startLength],
                ShiftPhase.Incident when CupSwingFrames != null && CupSwingFrames.Length > 0 =>
                    CupSwingFrames[(frame - startLength - CupFrames.Length) % CupSwingFrames.Length],
                ShiftPhase.Incident => CupFrames[frame % CupFrames.Length],
                _ => CupFrames[0]
            };
            if (sprite == null) return false;
            if (cupRenderer.sprite != sprite) cupRenderer.sprite = sprite;
            return true;
        }
        public static readonly Vector2 SecuritySpawn = new Vector2(-15, 6);
        public static readonly Vector2 IncidentSpawn = new Vector2(1, -8);
        public const int PixelsPerTile = 64;
        public const int SecurityRoomLayer = 8;
        public const float DoorWidth = 2;
        public const float RearWallDepth = .98f;
        public const int BlackoutChannels = 4;
        public static readonly int[] CameraRooms = { 10, 13, 11, 12, 8, 9, 16, 15, 14, 17, 18 };
        // Top-left coordinates in the CCTV schematic, in channel order.
        public static readonly Vector2[] CameraMapPositions =
        {
            new(399, 334), new(399, 64), new(154, 64), new(154, 334),
            new(51, 199), new(154, 199), new(516, 199), new(282, 153),
            new(282, 245), new(282, 64), new(282, 334)
        };

        public static int CameraChannel(int room) => System.Array.IndexOf(CameraRooms, room);

        internal static int AdjacentCamera(int current, Vector2Int direction)
        {
            if (direction == Vector2Int.zero) return current;
            int room = CameraRooms[current];
            // Follow the doors visually connected to the main shortcuts.
            if (direction == Vector2Int.right && room == 9 ||
                direction == Vector2Int.up && room == NightRoutes.TentacleCorridor)
                return CameraChannel(NightRoutes.PursuitCorridor);
            if (direction == Vector2Int.right && room == NightRoutes.PursuitCorridor) return CameraChannel(13);
            if (direction == Vector2Int.down && room == 13) return CameraChannel(16);

            int nearest = current;
            float bestScore = float.PositiveInfinity;
            Vector2 axis = new Vector2(direction.x, -direction.y);
            for (int i = 0; i < CameraMapPositions.Length; i++)
            {
                Vector2 delta = CameraMapPositions[i] - CameraMapPositions[current];
                float forward = Vector2.Dot(delta, axis);
                float sideways = Mathf.Abs(Vector2.Dot(delta, Vector2.Perpendicular(axis)));
                if (forward <= 0 || sideways > forward * 1.25f) continue;
                float score = forward + sideways * 1.5f;
                if (score >= bestScore) continue;
                bestScore = score;
                nearest = i;
            }
            return nearest;
        }
        public static readonly Vector2[] Centers = {
            new Vector2(-14,6), new Vector2(-14,-7), new Vector2(3,-8), new Vector2(20,7),
            new Vector2(20,-7), new Vector2(3,10), new Vector2(42,0), new Vector2(90,0),
            new Vector2(65,0), new Vector2(115,0), new Vector2(140,0)
        };
        public static readonly Vector2[] Sizes = {
            new Vector2(9,7), new Vector2(13,9), new Vector2(19,11), new Vector2(11,8),
            new Vector2(11,8), new Vector2(14,9), new Vector2(18,8), new Vector2(20,6),
            new Vector2(17,11), new Vector2(18,6), new Vector2(18,7)
        };
        public static readonly string[] RoomNames = { "감시실", "로비", "홀", "창고", "숙직실", "카운터", "홀 연결 복도", "카운터 연결 복도", "외부", "상부 우회로", "하부 우회로" };
        public static Vector2 RoomCenter(int layer) => Centers[Mathf.Clamp(layer-8,0,Centers.Length-1)];
        public static Rect Bounds(int layer) => new Rect(RoomCenter(layer)-Sizes[layer-8]/2, Sizes[layer-8]);
        // Coordinates in room plans are measured from the upper-left edge in player-sized tiles.
        public static Vector2 PlanPoint(int room, float column, float row)
        {
            Rect bounds = Bounds(room);
            return new Vector2(bounds.xMin + column, bounds.yMax - row);
        }
        public static int RoomLayer(Vector2 position)
        {
            for (int i=0;i<Centers.Length;i++)
                if (new Rect(Centers[i]-Sizes[i]/2,Sizes[i]).Contains(position)) return i+8;
            return 0;
        }
        public static int RoomMask(Vector2 position) => 1 | (1 << RoomLayer(position));
        public static void ViewRoom(Camera camera, int layer)
        {
            Vector2 position = RoomCenter(layer);
            camera.transform.SetPositionAndRotation(new Vector3(position.x, position.y, -25), Quaternion.identity);
            camera.orthographic = true;
            camera.cullingMask = 1 | (1 << layer);
            camera.orthographicSize = Mathf.Max(Sizes[layer-8].y * 0.55f, Sizes[layer-8].x / (16f/9f) * 0.55f);
        }
    }
}
