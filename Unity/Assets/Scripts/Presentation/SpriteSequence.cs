using UnityEngine;

namespace NightCafe
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SpriteSequence : MonoBehaviour
    {
        public Sprite[] frames;
        public float framesPerSecond = 10;
        public Transform faceToward;

        private SpriteRenderer display;
        private float elapsed;

        private void OnEnable()
        {
            display = GetComponent<SpriteRenderer>();
            elapsed = 0;
            if (frames != null && frames.Length > 0) display.sprite = frames[0];
        }

        private void LateUpdate()
        {
            if (frames == null || frames.Length == 0) return;
            elapsed += Time.deltaTime;
            display.sprite = frames[Mathf.FloorToInt(elapsed * framesPerSecond) % frames.Length];
            if (faceToward != null) display.flipX = faceToward.position.x < transform.position.x;
        }
    }
}
