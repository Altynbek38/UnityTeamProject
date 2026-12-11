using System;
using UnityEngine;

namespace BushPilot.Progression
{
    public enum HangarUpgradeType
    {
        TurboProp = 0,
        CargoStraps = 1,
        AuxFuelTank = 2
    }

    /// <summary>
    /// Persistent pilot wallet and hangar aircraft upgrades stored via PlayerPrefs.
    /// Allows pilots to spend delivery payouts on real gameplay upgrades (thrust, cargo protection, fuel).
    /// </summary>
    public static class PilotProgression
    {
        private const string BankKey = "BP_BankBalance";
        private const string TurboKey = "BP_Upgrade_TurboProp";
        private const string StrapsKey = "BP_Upgrade_CargoStraps";
        private const string TankKey = "BP_Upgrade_AuxFuelTank";
        private const string DeliveriesKey = "BP_CompletedDeliveries";
        private const string StreakKey = "BP_CurrentStreak";

        public static event Action OnProgressionChanged;

        public static int BankBalance => PlayerPrefs.GetInt(BankKey, 0);
        public static int CompletedDeliveries => PlayerPrefs.GetInt(DeliveriesKey, 0);
        public static int CurrentStreak => PlayerPrefs.GetInt(StreakKey, 0);
        public static float StreakMultiplier => CurrentStreak >= 4 ? 1.50f
            : CurrentStreak == 3 ? 1.30f : CurrentStreak == 2 ? 1.15f : 1f;
        public static string PilotRankTitle => CompletedDeliveries >= 9 ? "SKYWAY ACE"
            : CompletedDeliveries >= 5 ? "ALPINE VETERAN"
            : CompletedDeliveries >= 2 ? "BUSH PILOT" : "ROOKIE PILOT";
        public static bool HasTurboProp => PlayerPrefs.GetInt(TurboKey, 0) == 1;
        public static bool HasCargoStraps => PlayerPrefs.GetInt(StrapsKey, 0) == 1;
        public static bool HasAuxFuelTank => PlayerPrefs.GetInt(TankKey, 0) == 1;

        public static float ThrustMultiplier => HasTurboProp ? 1.15f : 1.0f;
        public static float CargoDamageMultiplier => HasCargoStraps ? 0.55f : 1.0f;
        public static float FuelCapacityMultiplier => HasAuxFuelTank ? 1.40f : 1.0f;

        public static int GetCost(HangarUpgradeType upgrade) => upgrade switch
        {
            HangarUpgradeType.TurboProp => 600,
            HangarUpgradeType.CargoStraps => 500,
            HangarUpgradeType.AuxFuelTank => 450,
            _ => 500
        };

        public static string GetTitle(HangarUpgradeType upgrade) => upgrade switch
        {
            HangarUpgradeType.TurboProp => "Turbo Prop (+15% Thrust)",
            HangarUpgradeType.CargoStraps => "Cargo Straps (-45% Damage)",
            HangarUpgradeType.AuxFuelTank => "Aux Tank (+40% Fuel)",
            _ => "Upgrade"
        };

        public static bool IsOwned(HangarUpgradeType upgrade) => upgrade switch
        {
            HangarUpgradeType.TurboProp => HasTurboProp,
            HangarUpgradeType.CargoStraps => HasCargoStraps,
            HangarUpgradeType.AuxFuelTank => HasAuxFuelTank,
            _ => false
        };

        public static int DeliveriesToUnlock(string contractId)
        {
            switch (contractId)
            {
                case "volatile_nitro": return 1;
                case "storm_ifr": return 2;
                case "lake_recon": return 3;
                default: return 0;
            }
        }

        public static bool CanLaunchContract(string contractId) =>
            CompletedDeliveries >= DeliveriesToUnlock(contractId);

        public static void RecordDeliverySuccess()
        {
            PlayerPrefs.SetInt(DeliveriesKey, CompletedDeliveries + 1);
            PlayerPrefs.SetInt(StreakKey, CurrentStreak + 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
        }

        public static void ResetStreak()
        {
            if (CurrentStreak == 0) return;
            PlayerPrefs.SetInt(StreakKey, 0);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
        }

        public static void AddEarnings(int amount)
        {
            if (amount <= 0) return;
            PlayerPrefs.SetInt(BankKey, BankBalance + amount);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
        }

        public static bool TrySpend(int amount)
        {
            if (amount <= 0) return true;
            if (BankBalance < amount) return false;
            PlayerPrefs.SetInt(BankKey, BankBalance - amount);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public static bool TryPurchase(HangarUpgradeType upgrade)
        {
            if (IsOwned(upgrade)) return false;
            int cost = GetCost(upgrade);
            if (BankBalance < cost) return false;

            PlayerPrefs.SetInt(BankKey, BankBalance - cost);
            PlayerPrefs.SetInt(GetKey(upgrade), 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        private static string GetKey(HangarUpgradeType upgrade) => upgrade switch
        {
            HangarUpgradeType.TurboProp => TurboKey,
            HangarUpgradeType.CargoStraps => StrapsKey,
            _ => TankKey
        };
    }
}
