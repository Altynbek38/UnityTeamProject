#if UNITY_EDITOR
using BushPilot.Progression;
using UnityEditor;
using UnityEngine;

namespace BushPilot.Editor
{
    /// <summary>Safe gameplay QA: changes career stats only, never wallet or upgrades.</summary>
    public static class BushPilotCareerTestTools
    {
        [MenuItem("Bush Pilot/QA/Career - Reset deliveries and streak")]
        private static void ResetCareer()
        {
            PlayerPrefs.DeleteKey("BP_CompletedDeliveries");
            PlayerPrefs.DeleteKey("BP_CurrentStreak");
            PlayerPrefs.Save();
            Debug.Log("[Bush Pilot QA] Career reset to Rookie. Wallet and hangar upgrades unchanged.");
        }

        [MenuItem("Bush Pilot/QA/Career - Unlock all six contracts (3 deliveries)")]
        private static void UnlockContracts()
        {
            PlayerPrefs.SetInt("BP_CompletedDeliveries", 3);
            PlayerPrefs.SetInt("BP_CurrentStreak", 0);
            PlayerPrefs.Save();
            Debug.Log($"[Bush Pilot QA] Contracts unlocked. Rank: {PilotProgression.PilotRankTitle}.");
        }
    }
}
#endif
