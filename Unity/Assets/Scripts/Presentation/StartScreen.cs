using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NightCafe
{
    public sealed class StartScreen : MonoBehaviour
    {
        [Header("Scene references")]
        public Button[] buttons;
        [SerializeField] private Button continueButton;
        public GameObject helpPanel;
        public Button closeHelpButton;
        [SerializeField] private string gameScene = "InGame";
        private int selected;
        private bool loading;
        internal bool CanContinue => continueButton != null && continueButton.interactable;
        private Button[] selectable;
        private Keyboard smokeKeyboard;

        private void Start()
        {
            CafeUi.ConfigureWindow();
            helpPanel.SetActive(false);
            buttons[0].onClick.AddListener(Begin);
            buttons[1].onClick.AddListener(ShowHelp);
            buttons[2].onClick.AddListener(Quit);
            if (continueButton != null) continueButton.onClick.AddListener(Continue);
            closeHelpButton.onClick.AddListener(CloseHelp);
            RefreshContinue();
            string[] args = Environment.GetCommandLineArgs();
            if (FindFirstObjectByType<FoundationSmokeTest>() != null) return;
            if (Array.IndexOf(args, "-foundationSmokeTest") >= 0) StartCoroutine(SmokeStart());
            else if (Array.IndexOf(args, "-continueSmokeTest") >= 0) SmokeContinue();
        }

        private IEnumerator SmokeStart()
        {
            CampaignProgress.Clear();
            RefreshContinue();
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            smokeKeyboard = InputSystem.AddDevice<Keyboard>();
            IEnumerator Tap(Key key)
            {
                InputSystem.QueueStateEvent(smokeKeyboard, new KeyboardState(key));
                yield return null; yield return null;
                InputSystem.QueueStateEvent(smokeKeyboard, new KeyboardState());
                yield return null; yield return null;
            }
            yield return new WaitForSeconds(.5f);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.RightArrow);
            bool opened = helpPanel.activeSelf;
            yield return Tap(Key.Escape);
            bool escapeLeavesHelpOpen = helpPanel.activeSelf;
            yield return Tap(Key.LeftArrow);
            bool closed = !helpPanel.activeSelf;
            bool mouseEnabled = GetComponent<GraphicRaycaster>() != null &&
                UnityEngine.EventSystems.EventSystem.current != null &&
                buttons[0].targetGraphic.raycastTarget && closeHelpButton.targetGraphic.raycastTarget;
            if (!opened || !escapeLeavesHelpOpen || !closed || !mouseEnabled || CanContinue)
            {
                File.WriteAllText(FoundationSmokeTest.OutputPath("player-smoke-test.txt"),
                    $"Start scene input failed: help opened with arrows={opened}, stayed open with Escape={escapeLeavesHelpOpen}, closed with Left={closed}, mouse options={mouseEnabled}, Continue={CanContinue}.");
                yield break;
            }
            if (!Application.isBatchMode) ScreenCapture.CaptureScreenshot(FoundationSmokeTest.OutputPath("01-start.png"));
            yield return Tap(Key.UpArrow);
            yield return Tap(Key.RightArrow);
        }

        private void OnDestroy()
        {
            if (smokeKeyboard != null && smokeKeyboard.added) InputSystem.RemoveDevice(smokeKeyboard);
        }

        private void Update()
        {
            var keys = Keyboard.current;
            if (keys == null || loading) return;
            if (helpPanel.activeSelf)
            {
                if (keys.leftArrowKey.wasPressedThisFrame) CloseHelp();
                return;
            }
            int direction = CafeUi.Arrow(keys).y;
            if (direction != 0)
            {
                int count = selectable.Length;
                selected = (selected + count - direction) % count;
            }
            MarkSelection();
            if (keys.rightArrowKey.wasPressedThisFrame || keys.eKey.wasPressedThisFrame)
                selectable[selected].onClick.Invoke();
        }
        private void RefreshContinue()
        {
            if (continueButton != null)
            {
                int savedDay = CampaignProgress.SavedDay;
                continueButton.interactable = savedDay > 0;
                continueButton.GetComponentInChildren<Text>().text = savedDay > 0
                    ? $"02     이어하기 · {savedDay}일차" : "02     이어하기";
            }
            selectable = CanContinue ? new[] { buttons[0], continueButton, buttons[1], buttons[2] } : buttons;
            selected = 0;
            MarkSelection();
        }
        private void MarkSelection()
        {
            if (continueButton != null && !CanContinue) continueButton.GetComponent<CafeButtonStyle>().Select(false);
            for (int i = 0; i < selectable.Length; i++)
                selectable[i].GetComponent<CafeButtonStyle>().Select(i == selected);
        }
        public void Begin()
        {
            if (loading) return;
            CampaignProgress.Save(1);
            LoadNight(1);
        }

        private void Continue()
        {
            int day = CampaignProgress.SavedDay;
            if (!loading && day != 0) LoadNight(day);
        }

        private void LoadNight(int day)
        {
            loading = true;
            NightGame.EnterCampaignAt(day);
            SceneManager.LoadScene(gameScene);
        }

        private void SmokeContinue()
        {
            const string result = "continue-smoke-test.txt";
            int day = CampaignProgress.SavedDay;
            if (day != CampaignProgress.LastDay || !CanContinue)
            {
                File.WriteAllText(FoundationSmokeTest.OutputPath(result), "FAIL: expected the saved fifth day after relaunch.");
                Application.Quit(1);
                return;
            }
            var probe = new GameObject("Continue smoke test");
            DontDestroyOnLoad(probe);
            probe.AddComponent<ContinueSmokeTest>();
            continueButton.onClick.Invoke();
        }
        public void ShowHelp() => helpPanel.SetActive(true);
        public void CloseHelp() => helpPanel.SetActive(false);
        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
