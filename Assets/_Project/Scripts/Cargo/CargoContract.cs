using UnityEngine;

namespace BushPilot.Cargo
{
    public enum DeliveryType
    {
        RunwayUnload = 0,
        ParachuteAirdrop = 1
    }

    public enum ContractSpecialRule
    {
        None = 0,
        VolatileNitro = 1,
        StormIFR = 2,
        LakeRecon = 3
    }

    /// <summary>
    /// Data-driven ScriptableObject describing a bush-pilot cargo delivery contract.
    /// Supports 6 distinct flight archetypes: Express, Heavy, Airdrop, Volatile Nitro, Storm IFR, and Lake Recon.
    /// </summary>
    [CreateAssetMenu(fileName = "NewCargoContract", menuName = "Bush Pilot/Cargo Contract")]
    public class CargoContract : ScriptableObject
    {
        [Header("Contract Info")]
        public string contractId = "contract_medical";
        public string contractTitle = "Medical Express";
        public string cargoName = "Emergency Medkits";
        [TextArea(2, 3)]
        public string briefDescription = "Lightweight fragile medical supplies. Land smoothly before time runs out.";

        [Header("Physical Cargo Properties")]
        [Range(5f, 250f)] public float weightKg = 25f;
        [Range(0f, 1f)] public float fragility = 0.85f;

        [Header("Delivery Rules & Weather")]
        public DeliveryType deliveryType = DeliveryType.RunwayUnload;
        public ContractSpecialRule specialRule = ContractSpecialRule.None;
        public float timeLimitSeconds = 150f;
        public int baseReward = 850;

        // Runtime route assignment (set dynamically from pilot's current airstrip)
        [HideInInspector] public int targetAirstripOffset = 1;

        public bool RequiresAirdrop => deliveryType == DeliveryType.ParachuteAirdrop;
        public bool IsVolatile => specialRule == ContractSpecialRule.VolatileNitro;
        public bool IsStormy => specialRule == ContractSpecialRule.StormIFR;
        public bool IsLakeRecon => specialRule == ContractSpecialRule.LakeRecon;

        public string GetTagLabel()
        {
            if (RequiresAirdrop) return "AIRDROP [G]";
            if (IsVolatile) return "VOLATILE! <48°";
            if (IsStormy) return "STORM 22KT IFR";
            if (IsLakeRecon) return "LOW-ALT RECON";
            if (weightKg >= 160f) return $"HEAVY {weightKg:0}KG";
            return "EXPRESS";
        }

        public static CargoContract[] CreateDefaultPresets()
        {
            return new[]
            {
                Make("medical_express", "01. Medical Express", "Fragile Medkits",
                    "Fast, lightweight & very fragile. Keep landings butter-smooth and beat the clock.",
                    20f, 0.90f, DeliveryType.RunwayUnload, ContractSpecialRule.None, 130f, 850, 1),

                Make("heavy_generator", "02. Heavy Generator", "Mining Power Unit",
                    "220 kg heavy load! Long takeoff run — use 15° Flaps on takeoff and 30° Flaps on approach.",
                    220f, 0.25f, DeliveryType.RunwayUnload, ContractSpecialRule.None, 185f, 1150, 2),

                Make("camp_airdrop", "03. Mountain Airdrop", "Parachute Supply Crate",
                    "Locate the orange smoke camp in the valley, press [G] to drop the crate, then land at the outpost!",
                    85f, 0.45f, DeliveryType.ParachuteAirdrop, ContractSpecialRule.None, 190f, 1350, 3),

                Make("volatile_nitro", "04. Volatile Nitro", "Pressurized Fuel Drums",
                    "EXTREME RISK: Banking past 48° or making a Hard landing will detonate the cargo! Huge payout.",
                    70f, 1.0f, DeliveryType.RunwayUnload, ContractSpecialRule.VolatileNitro, 175f, 1650, 1),

                Make("storm_ifr", "05. Storm Emergency", "Storm Relief Supplies",
                    "Severe overcast storm, thick mountain fog, and 22 KT gusting crosswinds. Trust your gauges & PAPI!",
                    110f, 0.55f, DeliveryType.RunwayUnload, ContractSpecialRule.StormIFR, 195f, 1550, 2),

                Make("lake_recon", "06. Timber Lake Recon", "Survey Photographer",
                    "Skim below 48m altitude over Timber Lake to capture aerial photos, then deliver the crew safely!",
                    35f, 0.70f, DeliveryType.RunwayUnload, ContractSpecialRule.LakeRecon, 180f, 1250, 3)
            };
        }

        private static CargoContract Make(
            string id, string title, string cargo, string desc, float kg, float frag,
            DeliveryType type, ContractSpecialRule rule, float timeSec, int pay, int offset)
        {
            CargoContract c = CreateInstance<CargoContract>();
            c.contractId = id;
            c.contractTitle = title;
            c.cargoName = cargo;
            c.briefDescription = desc;
            c.weightKg = kg;
            c.fragility = frag;
            c.deliveryType = type;
            c.specialRule = rule;
            c.timeLimitSeconds = timeSec;
            c.baseReward = pay;
            c.targetAirstripOffset = offset;
            return c;
        }
    }
}
