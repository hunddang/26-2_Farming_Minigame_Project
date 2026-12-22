using System;
using UnityEngine;

namespace NightCafe
{
    internal static class CampaignProgress
    {
        public const int LastDay = 5;
        private const string SaveKey = "NightCafe.CampaignDay";
        private static string key;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void SelectProfile()
        {
            string[] args = Environment.GetCommandLineArgs();
            key = Array.IndexOf(args, "-foundationSmokeTest") >= 0 ||
                  Array.IndexOf(args, "-continueSmokeTest") >= 0 ? SaveKey + ".QA" : SaveKey;
        }

        private static string PreferenceKey => key ?? SaveKey;

        public static int SavedDay
        {
            get
            {
                int day = PlayerPrefs.GetInt(PreferenceKey, 0);
                return day >= 1 && day <= LastDay ? day : 0;
            }
        }

        public static void Save(int day)
        {
            PlayerPrefs.SetInt(PreferenceKey, Mathf.Clamp(day, 1, LastDay));
            PlayerPrefs.Save();
        }

        public static void Clear()
        {
            PlayerPrefs.DeleteKey(PreferenceKey);
            PlayerPrefs.Save();
        }
    }
}
