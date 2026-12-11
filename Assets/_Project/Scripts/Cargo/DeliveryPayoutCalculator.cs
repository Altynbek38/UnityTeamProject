using BushPilot.Flight;
using UnityEngine;

namespace BushPilot.Cargo
{
    public struct DeliveryReceipt
    {
        public string ContractTitle;
        public string CargoName;
        public LandingGrade LandingGrade;
        public float IntegrityPercent;
        public float ElapsedSeconds;
        public bool OnTime;
        public bool RequiredAirdrop;
        public bool AirdropHit;
        public float AirdropDistanceMeters;
        public int BaseReward;
        public int LandingBonus;
        public int IntegrityPenalty;
        public int TimeBonus;
        public int AirdropBonus;
        public int FuelEcoBonus;
        public float FuelRemainingPercent;
        public int SpecialMissionBonus;
        public int StreakBonus;
        public float StreakMultiplier;
        public int TotalPayout;
    }

    /// <summary>
    /// Pure C# domain service (no MonoBehaviour) that calculates itemized cargo delivery payouts.
    /// Easy to read, explain, and unit-test independently of Unity scenes.
    /// </summary>
    public static class DeliveryPayoutCalculator
    {
        public static DeliveryReceipt Calculate(
            CargoContract contract,
            LandingGrade grade,
            float integrityPercent,
            float elapsedSeconds,
            bool airdropHit,
            float airdropDistanceMeters,
            float fuelRemainingPercent = 100f)
        {
            int basePay = contract != null ? contract.baseReward : 500;
            float clampedIntegrity = Mathf.Clamp(integrityPercent, 0f, 100f);

            int landingBonus = grade switch
            {
                LandingGrade.Perfect => Mathf.RoundToInt(basePay * 0.35f),
                LandingGrade.Good => Mathf.RoundToInt(basePay * 0.10f),
                LandingGrade.Hard => -Mathf.RoundToInt(basePay * 0.20f),
                _ => 0
            };

            float integrityRatio = clampedIntegrity / 100f;
            int integrityPenalty = Mathf.RoundToInt(basePay * (1f - integrityRatio) * 0.65f);

            bool onTime = contract == null || elapsedSeconds <= contract.timeLimitSeconds;
            int timeBonus = onTime ? 150 : 0;

            int airdropBonus = 0;
            bool reqDrop = contract != null && contract.RequiresAirdrop;
            if (reqDrop && airdropHit)
            {
                airdropBonus = airdropDistanceMeters <= 25f ? 350 : (airdropDistanceMeters <= 65f ? 200 : 50);
            }

            int fuelEcoBonus = fuelRemainingPercent >= 25f ? 150 : 0;
            int total = Mathf.Max(100, basePay + landingBonus - integrityPenalty + timeBonus + airdropBonus + fuelEcoBonus);

            return new DeliveryReceipt
            {
                ContractTitle = contract != null ? contract.contractTitle : "Standard Delivery",
                CargoName = contract != null ? contract.cargoName : "Supplies",
                LandingGrade = grade,
                IntegrityPercent = clampedIntegrity,
                ElapsedSeconds = elapsedSeconds,
                OnTime = onTime,
                RequiredAirdrop = reqDrop,
                AirdropHit = airdropHit,
                AirdropDistanceMeters = airdropDistanceMeters,
                BaseReward = basePay,
                LandingBonus = landingBonus,
                IntegrityPenalty = integrityPenalty,
                TimeBonus = timeBonus,
                AirdropBonus = airdropBonus,
                FuelEcoBonus = fuelEcoBonus,
                FuelRemainingPercent = fuelRemainingPercent,
                SpecialMissionBonus = 0,
                StreakBonus = 0,
                StreakMultiplier = 1f,
                TotalPayout = total
            };
        }
    }
}
