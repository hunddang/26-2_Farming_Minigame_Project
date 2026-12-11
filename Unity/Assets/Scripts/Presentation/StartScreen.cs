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
        public GameObject helpPanel;
        public Button closeHelpButton;
        [SerializeField] private string gameScene = "InGame";
        private int selected;
        private bool loading;
        private Keyboard smokeKeyboard;

        private void Start()
        {
            CafeUi.ConfigureWindow();
            helpPanel.SetActive(false);
            buttons[0].onClick.AddListener(Begin);
            buttons[1].onClick.AddListener(ShowHelp);
            buttons[2].onClick.AddListener(Quit);
            closeHelpButton.onClick.AddListener(CloseHelp);
            MarkSelection();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-foundationSmokeTest") >= 0) StartCoroutine(SmokeStart());
        }

        private IEnumerator SmokeStart()
        {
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
            yield return Tap(Key.LeftArrow);
            bool closed = !helpPanel.activeSelf;
            bool mouseEnabled = GetComponent<GraphicRaycaster>() != null &&
                UnityEngine.EventSystems.EventSystem.current != null &&
                buttons[0].targetGraphic.raycastTarget && closeHelpButton.targetGraphic.raycastTarget;
            if (!opened || !closed || !mouseEnabled)
            {
                File.WriteAllText(FoundationSmokeTest.OutputPath("player-smoke-test.txt"),
                    $"Start scene input failed: help opened with arrows={opened}, closed with Left={closed}, mouse options={mouseEnabled}.");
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
                if (keys.escapeKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame) CloseHelp();
                return;
            }
            if (keys.upArrowKey.wasPressedThisFrame) selected = (selected + buttons.Length - 1) % buttons.Length;
            if (keys.downArrowKey.wasPressedThisFrame) selected = (selected + 1) % buttons.Length;
            MarkSelection();
            if (keys.rightArrowKey.wasPressedThisFrame || keys.eKey.wasPressedThisFrame) buttons[selected].onClick.Invoke();
        }
        private void MarkSelection()
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].GetComponent<CafeButtonStyle>().Select(i == selected);
            }
        }
        public void Begin()
        {
            if (loading) return;
            loading = true;
            NightGame.ResetCampaignEntry();
            SceneManager.LoadScene(gameScene);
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
