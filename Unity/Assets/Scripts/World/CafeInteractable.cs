using UnityEngine;

namespace NightCafe
{
    public enum InteractionKind { Camera, Note, RuleBook, Recipe, Cup, Ingredient, Door, Inspect, NightTask, Story, Flashlight, Storage }

    public sealed class CafeInteractable : MonoBehaviour
    {
        public InteractionKind kind;
        public string title;
        [TextArea] public string description;
        public Ingredient ingredient;
        public NightAction nightAction;
        public int taskIndex;
        public StoryAction storyAction;
        public bool isOpen;
        public bool securityDoor;
        [SerializeField] private SpriteRenderer marker;
        [SerializeField] private Color original = Color.white;
        [SerializeField] private Vector2 accessOffset, accessTileSize;

        public Vector2 InteractionPoint
        {
            get
            {
                Vector2 point = transform.position;
                if (accessTileSize.x > 0) return point + accessOffset;
                int room = gameObject.layer;
                if (room >= CafeWorld.SecurityRoomLayer && room - CafeWorld.SecurityRoomLayer < CafeWorld.Sizes.Length)
                {
                    // Wall-mounted objects are reached from the floor below the wall.
                    float floorEdge = CafeWorld.Bounds(room).yMax - CafeWorld.RearWallDepth;
                    point.y = Mathf.Min(point.y, floorEdge - .05f);
                }
                return point;
            }
        }

        public void ConfigureAccessTile(Vector2 center, Vector2 size)
        {
            accessOffset = center - (Vector2)transform.position;
            accessTileSize = size;
        }

        public bool AllowsInteractionFrom(Vector2 position)
        {
            if (accessTileSize.x <= 0) return true;
            Vector2 delta = position - InteractionPoint;
            return CafeWorld.RoomLayer(position) == gameObject.layer &&
                Mathf.Abs(delta.x) < accessTileSize.x * .5f && Mathf.Abs(delta.y) < accessTileSize.y * .5f;
        }

        private void Awake()
        {
            if (marker == null) marker = GetComponent<SpriteRenderer>();
            original = marker.color;
            if (kind == InteractionKind.Door) SetDoor(isOpen);
        }

        public void ConfigureMarker(SpriteRenderer value)
        {
            marker = value;
            original = value.color;
        }

        public void Highlight(bool enabled)
        {
            if (marker != null) marker.color = enabled ? CafeUi.Amber : BaseColor;
        }

        private Color BaseColor => kind == InteractionKind.Door && isOpen
            ? new Color(original.r, original.g, original.b, 0.2f) : original;

        public void SetDoor(bool open)
        {
            isOpen = open;
            var obstacle = GetComponent<BoxCollider2D>();
            if (obstacle != null) obstacle.enabled = !open;
            if (marker == null) marker = GetComponent<SpriteRenderer>();
            if (marker != null) marker.color = BaseColor;
        }
    }
}
