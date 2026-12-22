using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NightCafe
{
    public sealed class ContinueSmokeTest : MonoBehaviour
    {
        private IEnumerator Start()
        {
            float deadline = Time.realtimeSinceStartup + 20;
            while (SceneManager.GetActiveScene().name != "InGame" && Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return null;
            var game = FindFirstObjectByType<NightGame>();
            bool passed = game != null && game.Day == 5 && game.Fifth?.Stage == FinaleStage.Blackout &&
                CafeWorld.RoomLayer(game.World.Player.PlanPosition) == CafeWorld.SecurityRoomLayer &&
                !game.World.Player.FlashlightOn &&
                game.World.FlashlightPickup.gameObject.activeSelf &&
                CampaignProgress.SavedDay == 5;
            File.WriteAllText(FoundationSmokeTest.OutputPath("continue-smoke-test.txt"), passed
                ? "PASS: after relaunch, Continue starts saved night 5 in security with a fresh incident."
                : "FAIL: Continue did not reopen night 5 at the start of its incident.");
            CampaignProgress.Clear();
            Application.Quit(passed ? 0 : 1);
        }
    }
}
