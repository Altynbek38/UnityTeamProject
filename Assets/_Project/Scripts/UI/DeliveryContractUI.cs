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
        private Image _airdropBannerBg;
        private GameObject _lakePanel;
        private Image _lakeFill;
        private Text _lakeText;
        private GameObject _receiptPanel;
        private Text _receiptBodyText;

        private void Start()
        {
            _aircraft = FindAnyObjectByType<AircraftController>();
            _missionManager = FindAnyObjectByType<MissionManager>();
            if (_aircraft != null)
            {
                _cargoBay = _aircraft.GetComponent<CargoBay>();
                _dropSystem = _aircraft.GetComponent<CargoDropSystem>();
            }

            BuildUi();
            // All new systems bootstrap themselves; no Mission02 scene changes necessary.
            if (GetComponent<FlightRandomEvents>() == null) gameObject.AddComponent<FlightRandomEvents>();
            if (GetComponent<PilotRadioComms>() == null) gameObject.AddComponent<PilotRadioComms>();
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
                    ? (_cargoBay.IsLakeReconCompleted ? " | <color=#55FF88>LAKE PHOTO OK!</color>" : $" | LAKE <68M: {_cargoBay.LakeReconProgress * 100f:0}%")
                    : (c.IsVolatile ? " | <color=#FF5555>MAX BANK 48°!</color>" : string.Empty));

            _cargoStatusText.text =
                $"<color=#FFBB44>{c.cargoName.ToUpperInvariant()}</color>  |  {weightTxt}\n" +
                $"INTEGRITY <color={intColor}>{_cargoBay.IntegrityPercent:0}%</color>  |  TIME {remaining:0}S{extraStatus}";

            bool feedback = _dropSystem != null && _dropSystem.FeedbackTimer > 0f;
            float distance = _dropSystem != null ? _dropSystem.DistanceToDropZone : 9999f;
            bool approaching = _dropSystem != null && _dropSystem.CanDropNow && distance < 450f;
            bool showBanner = feedback || approaching;
            if (_airdropBanner != null) _airdropBanner.SetActive(showBanner);
            if (showBanner && _airdropBannerText != null)
            {
                if (feedback)
                {
                    _airdropBannerText.text = _dropSystem.LastFeedbackMessage;
                    _airdropBannerBg.color = new Color(.13f, .41f, .42f, .96f);
                }
                else if (distance > 200f)
                {
                    _airdropBannerText.text = $"CAMP AHEAD  •  {distance:0}m   |   ALIGN WITH ORANGE SMOKE";
                    _airdropBannerBg.color = new Color(.53f, .35f, .09f, .96f);
                }
                else if (distance >= 80f)
                {
                    _airdropBannerText.text = $"RECOMMENDED DROP WINDOW   •   {distance:0}m   |   PRESS [G]";
                    float pulse = .85f + .15f * Mathf.Sin(Time.unscaledTime * 8f);
                    _airdropBannerBg.color = new Color(.05f, .48f * pulse, .31f * pulse, .97f);
                }
                else
                {
                    _airdropBannerText.text = $"OVER THE CAMP   •   {distance:0}m   |   DROP NOW [G]";
                    _airdropBannerBg.color = new Color(.66f, .28f, .06f, .97f);
                }
            }

            if (_lakePanel != null)
            {
                _lakePanel.SetActive(c.IsLakeRecon);
                if (c.IsLakeRecon)
                {
                    float pct = _cargoBay.LakeReconProgress;
                    _lakeFill.fillAmount = pct;
                    float dist = Vector2.Distance(new Vector2(_aircraft.transform.position.x, _aircraft.transform.position.z),
                        new Vector2(-560f, 640f));
                    bool inCorridor = dist < 340f && _aircraft.Altitude < 68f;
                    _lakeFill.color = _cargoBay.IsLakeReconCompleted ? MenuUiFactory.Green :
                        (inCorridor ? MenuUiFactory.Gold : new Color(.35f, .56f, .67f));
                    _lakeText.text = _cargoBay.IsLakeReconCompleted
                        ? "TIMBER LAKE  /  PHOTOS CAPTURED  ✓"
                        : $"LAKE PHOTO SCAN  {pct * 100f:0}%   •   ALT {_aircraft.Altitude:0}m / MAX 68m";
                }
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
                (r.SpecialMissionBonus > 0 ? $"VIP Dispatch Challenge:      +${r.SpecialMissionBonus}\n" : "") +
                $"Streak Bonus (x{r.StreakMultiplier:0.00}):         +${r.StreakBonus}\n" +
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
            _airdropBannerBg = dropCue.GetComponent<Image>();
            _airdropBanner = dropCue.gameObject;
            _airdropBanner.SetActive(false);

            // 3. Timber Lake three-second continuous scan: unobtrusive, color-coded HUD.
            RectTransform scan = HudElementFactory.CreatePanel(root, "LakeScanHUD", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -84f), new Vector2(436f, 58f), new Color(.035f, .065f, .09f, .94f));
            _lakeText = HudElementFactory.CreateLabel(scan, font, "LakeScanText", "LAKE PHOTO SCAN", 12,
                FontStyle.Bold, MenuUiFactory.Cream, new Vector2(0f, 11f), new Vector2(412f, 26f));
            RectTransform progressTrack = HudElementFactory.CreatePanel(scan, "ScanTrack", new Vector2(.5f, .5f),
                new Vector2(.5f, .5f), new Vector2(0f, -16f), new Vector2(400f, 8f), new Color(.12f, .18f, .22f));
            RectTransform fill = HudElementFactory.CreatePanel(progressTrack, "ScanFill", new Vector2(.5f, .5f),
                new Vector2(.5f, .5f), Vector2.zero, new Vector2(400f, 8f), MenuUiFactory.Gold);
            _lakeFill = fill.GetComponent<Image>();
            _lakeFill.sprite = HudElementFactory.GetWhiteSprite();
            _lakeFill.type = Image.Type.Filled;
            _lakeFill.fillMethod = Image.FillMethod.Horizontal;
            _lakeFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _lakeFill.fillAmount = 0f;
            _lakePanel = scan.gameObject;
            _lakePanel.SetActive(false);

            // 4. Itemized Delivery Receipt Modal
            RectTransform receipt = HudElementFactory.CreatePanel(
                root, "DeliveryReceipt", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(470f, 370f), new Color(0.06f, 0.09f, 0.14f, 0.96f), true);
            HudElementFactory.CreateLabel(receipt, font, "RecTitle", "DELIVERY LOGBOOK RECEIPT", 18, FontStyle.Bold, new Color(0.35f, 1f, 0.55f), new Vector2(0f, 150f), new Vector2(430f, 30f));
            _receiptBodyText = HudElementFactory.CreateLabel(receipt, font, "RecBody", "", 13, FontStyle.Bold, Color.white, new Vector2(0f, 12f), new Vector2(420f, 230f), TextAnchor.UpperLeft);

            MenuUiFactory.CreateButton(receipt, "NEXT LEG • DISPATCH MAP", new Vector2(0.5f, 0f), new Vector2(-108f, 38f), new Vector2(214f, 42f), true,
                () => { _receiptPanel.SetActive(false); FindAnyObjectByType<BushPilotGameMenu>()?.OpenDispatchMap(); }, 13);
            MenuUiFactory.CreateButton(receipt, "MAIN MENU", new Vector2(0.5f, 0f), new Vector2(112f, 38f), new Vector2(196f, 42f), false,
                () => { _receiptPanel.SetActive(false); FindAnyObjectByType<BushPilotGameMenu>()?.OpenMainMenu(); }, 13);

            _receiptPanel = receipt.gameObject;
            _receiptPanel.SetActive(false);
        }
    }
}
