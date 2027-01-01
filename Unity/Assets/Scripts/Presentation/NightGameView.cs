using UnityEngine;
using UnityEngine.UI;

namespace NightCafe
{
    // All presentation objects are authored and serialized in the HUD prefab.
    public sealed class NightGameView : MonoBehaviour
    {
        [Header("HUD")]
        public Text prompt, toast, shiftTimer;
        public Image floodWarning;
        public InventoryView inventory;
        public Text completeHeader, completeTitle, failureHeader, failureTitle, failureBody;

        [Header("Dialogue")]
        public TextAsset dialogue;
        public Text subtitle;

        [Header("Authored overlays (inactive until opened)")]
        public GameObject rules, reading, cctv, pause, failure, complete;
        public Text readingTitle, readingBody, completeBody;
        public Text feedTitle;
        public RawImage feedImage;
        public Button[] cameraButtons, pauseButtons, failureButtons, completeButtons;

        private int displayedSeconds;
        private bool showingDiscovery;

        internal void ShowShiftTimer(float remaining, bool discovery)
        {
            int seconds = Mathf.CeilToInt(remaining);
            var panel = shiftTimer.transform.parent.gameObject;
            if (panel.activeSelf != (seconds > 0)) panel.SetActive(seconds > 0);
            if (seconds <= 0 || (displayedSeconds == seconds && showingDiscovery == discovery)) return;
            displayedSeconds = seconds;
            showingDiscovery = discovery;
            shiftTimer.text = $"{(discovery ? "현장 확인" : "남은 시간")}  {seconds / 60:00}:{seconds % 60:00}";
        }

        internal void ShowSubtitle(string text, bool overlayOpen)
        {
            var plate = (RectTransform)subtitle.transform.parent;
            bool visible = !string.IsNullOrEmpty(text);
            if (plate.gameObject.activeSelf != visible) plate.gameObject.SetActive(visible);
            if (!visible) return;

            float bottom = overlayOpen ? 10 : 152;
            if (plate.anchoredPosition.y != bottom) plate.anchoredPosition = new Vector2(0, bottom);
            if (subtitle.text != text) subtitle.text = text;
        }

        public void Bind(NightGame game)
        {
            inventory.Bind(game);
            pauseButtons[0].onClick.AddListener(game.Resume);
            pauseButtons[1].onClick.AddListener(game.ReturnToLobby);
            pauseButtons[2].onClick.AddListener(NightGame.Quit);
            failureButtons[0].onClick.AddListener(game.Retry);
            failureButtons[1].onClick.AddListener(game.ReturnToLobby);
            completeButtons[0].onClick.AddListener(game.FinishShift);
            completeButtons[1].onClick.AddListener(NightGame.Quit);
            HideOverlays();
        }

        public void HideOverlays()
        {
            foreach (var panel in new[] { rules, reading, cctv, pause, failure, complete })
                panel.SetActive(false);
        }
    }
}
