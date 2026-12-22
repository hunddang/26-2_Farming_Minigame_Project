using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NightCafe
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public sealed class NightPlayer : MonoBehaviour
    {
        public NightGame Game { get; set; }
        public Vector2 Facing { get; private set; } = Vector2.down;
        public bool FlashlightOn => Game != null && Game.FlashlightEquipped && flashlightPower;
        private Rigidbody2D body;
        [SerializeField] private SpriteRenderer appearance;
        public Sprite idleSprite;
        public Sprite[] walkFrames, runFrames;
        private bool flashlightPower;
        private Vector2 movement;
        private Vector3 appearanceRestPosition;
        private int standingOrder;
        private Vector2 lastPosition;
        private float animationTime;
        private bool wasMoving;
        private readonly List<(Collider2D footprint, SpriteRenderer[] sprites)> groundObjects = new();

        public Vector2 PlanPosition => transform.position;

        public void SnapFacingToCardinal()
        {
            Facing = Mathf.Abs(Facing.x) >= Mathf.Abs(Facing.y)
                ? new Vector2(Mathf.Sign(Facing.x), 0)
                : new Vector2(0, Mathf.Sign(Facing.y));
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.gravityScale = 0;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            GetComponent<CircleCollider2D>().radius = 0.31f;
            lastPosition = PlanPosition;
            if (appearance != null)
            {
                appearanceRestPosition = appearance.transform.localPosition;
                standingOrder = appearance.sortingOrder;
            }
        }

        internal void RegisterGroundObjects(Transform root)
        {
            foreach (var footprint in root.GetComponentsInChildren<Collider2D>(true))
            {
                // Furniture uses an inset base box or a polygon drawn around its feet.
                if (footprint.isTrigger || footprint is BoxCollider2D box && (box.offset.y >= 0 || box.name == "Wall"))
                    continue;
                if (footprint is not (BoxCollider2D or PolygonCollider2D)) continue;
                var sprites = footprint.GetComponentsInChildren<SpriteRenderer>(true);
                if (sprites.Length > 0) groundObjects.Add((footprint, sprites));
            }
        }

        private void Update()
        {
            movement = Vector2.zero;
            var keys = Keyboard.current;
            if (Game == null || Game.InputBlocked || keys == null) return;
            if (keys.wKey.isPressed) movement.y++;
            if (keys.sKey.isPressed) movement.y--;
            if (keys.aKey.isPressed) movement.x--;
            if (keys.dKey.isPressed) movement.x++;
            movement = Game.FilterDirection(movement, Facing);
            if (movement.sqrMagnitude > 0) Facing = movement;
            if (keys.fKey.wasPressedThisFrame && Game.FlashlightEquipped)
            {
                SetFlashlightPower(!flashlightPower);
                Game.audioCues?.Flashlight(FlashlightOn);
            }
            movement *= Game.Tuning.moveSpeed * (keys.leftShiftKey.isPressed ? Game.Tuning.runMultiplier : 1);
        }

        internal void SetFlashlightPower(bool on) => flashlightPower = on;

        private void FixedUpdate()
        {
            if (Game != null && !Game.InputBlocked) body.MovePosition(body.position + movement * Time.fixedDeltaTime);
        }

        private void LateUpdate()
        {
            Vector2 feet = PlanPosition;
            bool moving = Game != null && !Game.InputBlocked && (feet - lastPosition).sqrMagnitude > .000001f;
            bool running = moving && Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
            lastPosition = feet;
            Game?.audioCues?.Steps(moving, running);
            if (moving && !wasMoving) animationTime = 0;
            wasMoving = moving;
            if (appearance == null) return;
            if (idleSprite != null)
            {
                var frames = running ? runFrames : walkFrames;
                if (moving && frames != null && frames.Length > 0)
                {
                    appearance.sprite = frames[Mathf.FloorToInt(animationTime * (running ? 13 : 10)) % frames.Length];
                    animationTime += Time.deltaTime;
                }
                else appearance.sprite = idleSprite;
            }
            if (Facing.x != 0 && Mathf.Abs(Facing.x) >= Mathf.Abs(Facing.y))
                appearance.flipX = Facing.x < 0;

            int order = standingOrder;
            var playerBounds = appearance.bounds;
            int room = CafeWorld.RoomLayer(feet);
            foreach (var (footprint, sprites) in groundObjects)
            {
                if (!footprint.isActiveAndEnabled || footprint.gameObject.layer != room) continue;
                if (feet.y <= footprint.ClosestPoint(feet).y) continue;
                foreach (var sprite in sprites)
                {
                    if (!sprite.enabled || !sprite.gameObject.activeInHierarchy ||
                        sprite.sortingLayerID != appearance.sortingLayerID || sprite.sortingOrder < 0) continue;
                    var bounds = sprite.bounds;
                    if (bounds.min.x > playerBounds.max.x || bounds.max.x < playerBounds.min.x ||
                        bounds.min.y > playerBounds.max.y || bounds.max.y < playerBounds.min.y) continue;
                    order = Mathf.Min(order, sprite.sortingOrder - 1);
                }
            }
            if (appearance.sortingOrder != order) appearance.sortingOrder = order;
        }

        public void Teleport(Vector2 position)
        {
            movement = Vector2.zero;
            lastPosition = position;
            body.position = position;
            transform.position = position;
        }

        public void Reach(float progress)
        {
            float lift = Mathf.Sin(progress * Mathf.PI) * 0.18f;
            if (appearance != null)
            {
                appearance.transform.localPosition = appearanceRestPosition + Vector3.up * lift;
                return;
            }
            var head = transform.Find("Head");
            if (head != null) head.localPosition = new Vector3(0, 0.16f + lift, 0);
        }
    }
}
