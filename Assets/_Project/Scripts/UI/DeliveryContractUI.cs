using BushPilot.Cargo;
using BushPilot.Flight;
using BushPilot.Missions;
using UnityEngine;
using UnityEngine.UI;

namespace BushPilot.UI
{
    /// <summary>
    /// In-flight cargo overlay: compact top-left Cargo Status Pill, center Airdrop [G] cue banner,
    /// and the itemized Delivery Logbook Receipt (with Fuel Eco Bonus) upon landing completion.
    /// Contract selection and Hangar upgrades are cleanly handled in the Main Menu.
    /// </summary>
    public class DeliveryContractUI : MonoBehaviour
    {
        private AircraftController _aircraft;
        private CargoBay _cargoBay;
        private CargoDropSystem _dropSystem;
        private MissionManager _missionManager;

        private Canvas _canvas;
        private bool _isVisible = true;
        private Text _cargoStatusText;
        private GameObject _airdropBanner;
        private Text _airdropBannerText;
        private GameObject _receiptPanel;
        private Text _receiptBodyText;

        private void Start()
        {
            _aircraft = FindFirstObjectByType<AircraftController>();
            _missionManager = FindFirstObjectByType<MissionManager>();
            if (_aircraft != null)
            {
                _cargoBay = _aircraft.GetComponent<CargoBay>();
                _dropSystem = _aircraft.GetComponent<CargoDropSystem>();
            }

            BuildUi();
            if (_missionManager != null) _missionManager.OnDeliveryCompleted += ShowReceipt;
        }

        private void OnDestroy()
        {
            if (_missionManager != null) _missionManager.OnDeliveryCompleted -= ShowReceipt;
        }

        public void SetOverlayVisible(bool visible)
        {
            _isVisible = visible;
            if (_canvas != null) _canvas.enabled = visible;
        }

        private void Update()
        {
            if (_aircraft == null || _cargoBay == null) return;

            if (_receiptPanel != null && _receiptPanel.activeSelf && _missionManager != null
                && _missionManager.CurrentState != MissionState.Success)
                _receiptPanel.SetActive(false);

            UpdateStatusPillAndAirdropCue();
        }

        private void UpdateStatusPillAndAirdropCue()
        {
            CargoContract c = _cargoBay.ActiveContract;
            if (c == null || _cargoStatusText == null) return;

            float remaining = Mathf.Max(0f, c.timeLimitSeconds - _cargoBay.ElapsedSeconds);
            string intColor = _cargoBay.IntegrityPercent >= 75f ? "#55FF88" : (_cargoBay.IntegrityPercent >= 45f ? "#FFCC33" : "#FF5555");
            string weightTxt = _cargoBay.IsCargoOnBoard ? $"{c.weightKg:0} KG" : "DROPPED";
            string extraStatus = c.RequiresAirdrop
                ? (_cargoBay.IsAirdropLanded ? $" | DROP: {_cargoBay.AirdropGradeLabel} ({_cargoBay.AirdropDistanceMeters:0}M)"
                   : (_cargoBay.IsAirdropDropped ? " | CRATE FALLING..." : " | AIRDROP [G]"))
                : (c.IsLakeRecon
                    ? (_cargoBay.IsLakeReconCompleted ? " | <color=#55FF88>LAKE PHOTO OK!</color>" : $" | LAKE <52M: {_cargoBay.LakeReconProgress * 100f:0}%")
                    : (c.IsVolatile ? " | <color=#FF5555>MAX BANK 48°!</color>" : string.Empty));

            _cargoStatusText.text =
                $"<color=#FFBB44>{c.cargoName.ToUpperInvariant()}</color>  |  {weightTxt}\n" +
                $"INTEGRITY <color={intColor}>{_cargoBay.IntegrityPercent:0}%</color>  |  TIME {remaining:0}S{extraStatus}";

            bool hasFeedback = _dropSystem != null && _dropSystem.FeedbackTimer > 0f;
            bool nearDropZone = _dropSystem != null && _dropSystem.CanDropNow && _dropSystem.DistanceToDropZone < 180f;
            bool showBanner = hasFeedback || nearDropZone;

            if (_airdropBanner != null && _airdropBanner.activeSelf != showBanner)
                _airdropBanner.SetActive(showBanner);

            if (showBanner && _airdropBannerText != null)
            {
                _airdropBannerText.text = hasFeedback
                    ? _dropSystem.LastFeedbackMessage
                    : $"OVER CAMP DROP ZONE ({_dropSystem.DistanceToDropZone:0}M) — PRESS [G] TO DROP CARGO!";
            }
        }

        private void ShowReceipt(DeliveryReceipt r)
        {
            if (_receiptPanel == null || _receiptBodyText == null) return;

            string dropLine = r.RequiredAirdrop
                ? $"Airdrop Accuracy ({r.AirdropDistanceMeters:0}m):   +${r.AirdropBonus}\n"
                : string.Empty;

            _receiptBodyText.text =
                $"CONTRACT:  {r.ContractTitle}\n" +
                $"CARGO:     {r.CargoName}\n" +
                $"--------------------------------------\n" +
                $"Base Contract Pay:        ${r.BaseReward}\n" +
                $"Landing ({r.LandingGrade}):       {(r.LandingBonus >= 0 ? "+" : "")}${r.LandingBonus}\n" +
                $"Cargo Integrity ({r.IntegrityPercent:0}%):  -${r.IntegrityPenalty}\n" +
                dropLine +
                $"Fuel Eco Bonus ({r.FuelRemainingPercent:0}%):     +${r.FuelEcoBonus}\n" +
                $"Time Bonus ({r.ElapsedSeconds:0}s):         +${r.TimeBonus}\n" +
                $"--------------------------------------\n" +
                $"<color=#55FF88>TOTAL PAYOUT:             ${r.TotalPayout}</color>";

            _receiptPanel.SetActive(true);
        }

        private void BuildUi()
        {
            Font font = HudElementFactory.ResolveAviationFont();
            _canvas = HudElementFactory.CreateOverlayCanvas(transform, "BushPilot_DeliveryUI_Canvas", 110);
            _canvas.enabled = _isVisible;
            RectTransform root = _canvas.GetComponent<RectTransform>();

            // 1. Live Cargo Status Pill (Top-Left)
            RectTransform pill = HudElementFactory.CreatePanel(
                root, "CargoStatusPill", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -18f), new Vector2(436f, 54f), new Color(0.07f, 0.10f, 0.14f, 0.88f));
            _cargoStatusText = HudElementFactory.CreateLabel(pill, font, "CargoStatusTxt", "CARGO READY", 12, FontStyle.Bold, Color.white, new Vector2(8f, 0f), new Vector2(412f, 44f), TextAnchor.MiddleLeft);

            // 2. Airdrop Cue / Feedback Banner
            RectTransform dropCue = HudElementFactory.CreatePanel(
                root, "AirdropCueBanner", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -152f), new Vector2(560f, 36f), new Color(0.85f, 0.36f, 0.05f, 0.95f));
            _airdropBannerText = HudElementFactory.CreateLabel(dropCue, font, "DropCueTxt", "", 13, FontStyle.Bold, Color.white, Vector2.zero, new Vector2(540f, 30f));
            _airdropBanner = dropCue.gameObject;
            _airdropBanner.SetActive(false);

            // 3. Itemized Delivery Receipt Modal
            RectTransform receipt = HudElementFactory.CreatePanel(
                root, "DeliveryReceipt", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(470f, 370f), new Color(0.06f, 0.09f, 0.14f, 0.96f), true);
            HudElementFactory.CreateLabel(receipt, font, "RecTitle", "DELIVERY LOGBOOK RECEIPT", 18, FontStyle.Bold, new Color(0.35f, 1f, 0.55f), new Vector2(0f, 150f), new Vector2(430f, 30f));
            _receiptBodyText = HudElementFactory.CreateLabel(receipt, font, "RecBody", "", 13, FontStyle.Bold, Color.white, new Vector2(0f, 12f), new Vector2(420f, 230f), TextAnchor.UpperLeft);

            MenuUiFactory.CreateButton(receipt, "NEXT LEG • DISPATCH MAP", new Vector2(0.5f, 0f), new Vector2(-108f, 38f), new Vector2(214f, 42f), true,
                () => { _receiptPanel.SetActive(false); FindFirstObjectByType<BushPilotGameMenu>()?.OpenDispatchMap(); }, 13);
            MenuUiFactory.CreateButton(receipt, "MAIN MENU", new Vector2(0.5f, 0f), new Vector2(112f, 38f), new Vector2(196f, 42f), false,
                () => { _receiptPanel.SetActive(false); FindFirstObjectByType<BushPilotGameMenu>()?.OpenMainMenu(); }, 13);

            _receiptPanel = receipt.gameObject;
            _receiptPanel.SetActive(false);
        }
    }
}
