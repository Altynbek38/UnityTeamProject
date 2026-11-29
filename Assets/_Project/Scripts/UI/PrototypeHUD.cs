using BushPilot.Flight;
using BushPilot.Input;
using BushPilot.Missions;
using UnityEngine;
using UnityEngine.UI;

namespace BushPilot.UI
{
    /// <summary>
    /// High-Definition Authentic Cessna 172 / MSFS Analog HUD:
    /// - 4 Crisp 4x-Supersampled Flight Instruments (Compass, Attitude, Airspeed, Altimeter+VSI)
    /// - Dedicated Mechanical Throttle & Flaps Quadrant Sub-panel with sliding Throttle Knob & 3-Notch Flap Lever (0° / 15° / 30°)
    /// - Top Bendix/King DME Avionics Radio Unit with amber digital LED readouts
    /// </summary>
    public class PrototypeHUD : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private AircraftController _aircraft;
        [SerializeField] private FlightInputAdapter _input;
        [SerializeField] private LandingDetector _landingDetector;
        [SerializeField] private MissionManager _missionManager;
        [SerializeField] private FlightCameraController _cameraController;

        private Canvas _hudCanvas;
        private Font _uiFont;

        // 1. Compass
        private RectTransform _compassDialRect;
        private RectTransform _compassWaypointBugRect;

        // 2. Attitude Horizon
        private RectTransform _attitudeBallRect;

        // 3. Airspeed
        private RectTransform _airspeedNeedleRect;
        private Text _airspeedDigitalText;

        // 4. Altimeter + Combined VSI Readout
        private RectTransform _altLongNeedleRect;
        private RectTransform _altShortNeedleRect;
        private Text _altDigitalText;
        private Text _vsiDigitalText;

        // 5. Mechanical Cessna Throttle & Flaps Quadrant
        private RectTransform _throttleKnobRect;
        private RectTransform _flapsKnobRect;
        private Text _gearAnnunciatorText;
        private Text _brakeAnnunciatorText;

        // Top Bendix/King DME Avionics Unit & Alerts
        private Text _dmeWaypointText;
        private Text _dmeTelemetryText;
        private GameObject _stallBannerObj;
        private GameObject _touchdownBannerObj;
        private Image _touchdownBannerBg;
        private Text _touchdownBannerText;

        private void Start()
        {
            ResolveReferences();
            BuildAuthenticCessnaHUD();
        }

        private void ResolveReferences()
        {
            if (_aircraft == null) _aircraft = FindFirstObjectByType<AircraftController>();
            if (_aircraft != null)
            {
                if (_input == null) _input = _aircraft.GetComponent<FlightInputAdapter>();
                if (_landingDetector == null) _landingDetector = _aircraft.GetComponent<LandingDetector>();
            }
            if (_missionManager == null) _missionManager = FindFirstObjectByType<MissionManager>();
            if (_cameraController == null) _cameraController = FindFirstObjectByType<FlightCameraController>();
        }

        private void Update()
        {
            if (_aircraft == null || _hudCanvas == null) return;

            UpdateCompassAndDmeRadio();
            UpdateAttitudeHorizon();
            UpdateAirspeedGauge();
            UpdateAltimeterAndVsiGauge();
            UpdateMechanicalQuadrantLevers();
            UpdateAlerts();
        }

        private void UpdateCompassAndDmeRadio()
        {
            float heading = _aircraft.transform.eulerAngles.y;
            if (_compassDialRect != null)
            {
                _compassDialRect.localRotation = Quaternion.Euler(0f, 0f, heading);
            }

            if (_missionManager != null)
            {
                Transform target = _missionManager.ActiveTargetTransform;
                if (target != null)
                {
                    Vector3 toTarget = target.position - _aircraft.transform.position;
                    float distMeters = toTarget.magnitude;
                    Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z);
                    float targetBearing = flatDir.sqrMagnitude > 0.1f
                        ? Quaternion.LookRotation(flatDir).eulerAngles.y
                        : heading;

                    float relativeBearing = Mathf.DeltaAngle(heading, targetBearing);
                    if (_compassWaypointBugRect != null)
                    {
                        _compassWaypointBugRect.localRotation = Quaternion.Euler(0f, 0f, -relativeBearing);
                    }

                    string wpCode = _missionManager.CurrentCheckpointIndex < _missionManager.TotalCheckpoints
                        ? $"NAV WP {_missionManager.CurrentCheckpointIndex + 1}/{_missionManager.TotalCheckpoints}"
                        : "ILS RWY";
                    _dmeWaypointText.text = $"{wpCode}  |  {_missionManager.StatusMessage.ToUpperInvariant()}";
                    _dmeTelemetryText.text = $"HDG {heading:000}°    BRG {targetBearing:000}°    DME {distMeters:0000} M    CONTRACT ${_missionManager.EarnedReward}";
                }
                else
                {
                    _dmeWaypointText.text = _missionManager.StatusMessage.ToUpperInvariant();
                    _dmeTelemetryText.text = $"HDG {heading:000}°";
                }
            }
        }

        private void UpdateAttitudeHorizon()
        {
            if (_attitudeBallRect == null) return;
            float pitchPx = Mathf.Clamp(_aircraft.CurrentPitchAngle * 1.45f, -36f, 36f);
            _attitudeBallRect.anchoredPosition = new Vector2(0f, pitchPx);
            _attitudeBallRect.localRotation = Quaternion.Euler(0f, 0f, -_aircraft.CurrentRollAngle);
        }

        private void UpdateAirspeedGauge()
        {
            if (_airspeedNeedleRect == null) return;
            float knots = _aircraft.SpeedKmh * 0.62f;
            float angleCW = Mathf.Clamp(knots / 200f, 0f, 1.05f) * 315f;
            _airspeedNeedleRect.localRotation = Quaternion.Euler(0f, 0f, -angleCW);

            if (_airspeedDigitalText != null)
            {
                _airspeedDigitalText.text = $"{_aircraft.SpeedKmh:000} KM/H";
            }
        }

        private void UpdateAltimeterAndVsiGauge()
        {
            float altMeters = Mathf.Max(0f, _aircraft.Altitude);
            if (_altLongNeedleRect != null)
            {
                float longAngleCW = (altMeters % 100f) / 100f * 360f;
                _altLongNeedleRect.localRotation = Quaternion.Euler(0f, 0f, -longAngleCW);
            }
            if (_altShortNeedleRect != null)
            {
                float shortAngleCW = (altMeters % 1000f) / 1000f * 360f;
                _altShortNeedleRect.localRotation = Quaternion.Euler(0f, 0f, -shortAngleCW);
            }
            if (_altDigitalText != null)
            {
                _altDigitalText.text = $"{altMeters:000} M";
            }
            if (_vsiDigitalText != null)
            {
                float vsi = _aircraft.VerticalSpeed;
                string sign = vsi >= 0.05f ? "+" : "";
                string col = Mathf.Abs(vsi) <= 2.2f ? "#55FF88" : (Mathf.Abs(vsi) <= 4.5f ? "#FFCC33" : "#FF5555");
                _vsiDigitalText.text = $"<color={col}>{sign}{vsi:F1}</color>";
            }
        }

        private void UpdateMechanicalQuadrantLevers()
        {
            float throttle = _input != null ? _input.Throttle : 0f;
            if (_throttleKnobRect != null)
            {
                // On our 160x160 Quadrant panel:
                // Throttle slot is at X = -38.8f, Y goes from -38.7f (0% IDLE) to +48.7f (100% MAX)
                float targetY = Mathf.Lerp(-38.7f, 48.7f, throttle);
                _throttleKnobRect.anchoredPosition = new Vector2(-38.8f, targetY);
            }

            if (_flapsKnobRect != null)
            {
                // Flaps slot is at X = +30.0f.
                // 3 mechanical detents: 0° UP = +41.0f, 15° T/O = +5.0f, 30° LND = -31.0f
                int flapIdx = _input != null ? _input.FlapIndex : 0;
                float targetFlapY = flapIdx switch
                {
                    0 => 41.0f,
                    1 => 5.0f,
                    _ => -31.0f
                };
                Vector2 cur = _flapsKnobRect.anchoredPosition;
                _flapsKnobRect.anchoredPosition = Vector2.Lerp(cur, new Vector2(30.0f, targetFlapY), 14f * Time.deltaTime);
            }

            if (_gearAnnunciatorText != null)
            {
                _gearAnnunciatorText.text = _aircraft.IsGrounded
                    ? "<color=#55FF77>GEAR GND</color>"
                    : "<color=#55CCFF>IN FLIGHT</color>";
            }

            if (_brakeAnnunciatorText != null)
            {
                bool brk = _input != null && _input.IsBraking;
                _brakeAnnunciatorText.text = brk
                    ? "<color=#FF4444>BRAKE ON</color>"
                    : $"<color=#FFBB44>THR {throttle * 100f:0}%</color>";
            }
        }

        private void UpdateAlerts()
        {
            bool stall = _aircraft.IsStalling && !_aircraft.IsCrashed;
            if (_stallBannerObj != null && _stallBannerObj.activeSelf != stall)
            {
                _stallBannerObj.SetActive(stall);
            }

            if (_landingDetector != null && _touchdownBannerObj != null)
            {
                LandingGrade grade = _landingDetector.LastTouchdownGrade;
                bool showTd = grade != LandingGrade.None;
                if (_touchdownBannerObj.activeSelf != showTd)
                {
                    _touchdownBannerObj.SetActive(showTd);
                }

                if (showTd)
                {
                    _touchdownBannerBg.color = grade switch
                    {
                        LandingGrade.Perfect => new Color(0.08f, 0.48f, 0.22f, 0.94f),
                        LandingGrade.Good => new Color(0.12f, 0.38f, 0.62f, 0.94f),
                        LandingGrade.Hard => new Color(0.65f, 0.38f, 0.06f, 0.94f),
                        _ => new Color(0.62f, 0.10f, 0.10f, 0.96f)
                    };

                    _touchdownBannerText.text = grade == LandingGrade.Crash
                        ? $"CRASHED — {_landingDetector.LastCrashReason}  (PRESS [T] TO RETRY)"
                        : $"TOUCHDOWN: {grade.ToString().ToUpperInvariant()}  (V/S: {_landingDetector.LastTouchdownVerticalSpeed:F1} M/S  |  BANK: {_landingDetector.LastTouchdownAngle:F0}°)";
                }
            }
        }

        private void BuildAuthenticCessnaHUD()
        {
            _uiFont = Font.CreateDynamicFontFromOSFont("Consolas", 16);
            if (_uiFont == null) _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Transform existing = transform.Find("BushPilot_AviationHUD_Canvas");
            if (existing != null) Destroy(existing.gameObject);

            GameObject canvasObj = new GameObject("BushPilot_AviationHUD_Canvas");
            canvasObj.transform.SetParent(transform, false);

            _hudCanvas = canvasObj.AddComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();
            RectTransform root = canvasObj.GetComponent<RectTransform>();

            Sprite spCompassDial = LoadCrispGaugeSprite("gauge_compass_dial");
            Sprite spCompassOverlay = LoadCrispGaugeSprite("gauge_compass_overlay");
            Sprite spCompassBug = LoadCrispGaugeSprite("gauge_compass_bug");
            Sprite spAttBall = LoadCrispGaugeSprite("gauge_attitude_ball");
            Sprite spAttOverlay = LoadCrispGaugeSprite("gauge_attitude_overlay");
            Sprite spAirspeed = LoadCrispGaugeSprite("gauge_airspeed_face");
            Sprite spAltimeter = LoadCrispGaugeSprite("gauge_altimeter_face");
            Sprite spNeedleLong = LoadCrispGaugeSprite("gauge_needle_long");
            Sprite spNeedleShort = LoadCrispGaugeSprite("gauge_needle_short");
            Sprite spQuadrantPanel = LoadCrispGaugeSprite("gauge_quadrant_panel");
            Sprite spKnobThrottle = LoadCrispGaugeSprite("gauge_knob_throttle");
            Sprite spKnobFlaps = LoadCrispGaugeSprite("gauge_knob_flaps");
            Sprite spNavRadio = LoadCrispGaugeSprite("gauge_nav_radio");

            // ====================================================================
            // BOTTOM 4-GAUGE CLUSTER + MECHANICAL THROTTLE & FLAPS SUB-PANEL
            // ====================================================================
            float dialSize = 160f;
            float spacing = 168f;
            float startX = -2.0f * spacing;
            float bottomY = 92f;

            // 1. Compass / Directional Gyro
            RectTransform g1 = CreateGaugeRoot(root, "Gauge1_Compass", new Vector2(startX + 0 * spacing, bottomY), dialSize);
            _compassDialRect = CreateGaugeLayer(g1, "CompassDial", spCompassDial, new Vector2(dialSize, dialSize));
            _compassWaypointBugRect = CreateGaugeLayer(g1, "WaypointBug", spCompassBug, new Vector2(dialSize, dialSize));
            CreateGaugeLayer(g1, "CompassOverlay", spCompassOverlay, new Vector2(dialSize, dialSize));

            // 2. Attitude Indicator (Artificial Horizon)
            RectTransform g2 = CreateGaugeRoot(root, "Gauge2_Attitude", new Vector2(startX + 1 * spacing, bottomY), dialSize);
            GameObject attMaskObj = new GameObject("AttitudeMask", typeof(RectTransform), typeof(Image), typeof(Mask));
            attMaskObj.transform.SetParent(g2, false);
            RectTransform attMaskRect = attMaskObj.GetComponent<RectTransform>();
            attMaskRect.sizeDelta = new Vector2(dialSize * 0.88f, dialSize * 0.88f);
            Image maskImg = attMaskObj.GetComponent<Image>();
            maskImg.sprite = spCompassDial;
            attMaskObj.GetComponent<Mask>().showMaskGraphic = false;

            _attitudeBallRect = CreateGaugeLayer(attMaskRect, "AttitudeBall", spAttBall, new Vector2(dialSize * 1.18f, dialSize * 1.18f));
            CreateGaugeLayer(g2, "AttitudeOverlay", spAttOverlay, new Vector2(dialSize, dialSize));

            // 3. Airspeed Indicator
            RectTransform g3 = CreateGaugeRoot(root, "Gauge3_Airspeed", new Vector2(startX + 2 * spacing, bottomY), dialSize);
            CreateGaugeLayer(g3, "AirspeedFace", spAirspeed, new Vector2(dialSize, dialSize));
            _airspeedDigitalText = CreateLabel(g3, "SpeedKmhDrum", "000 KM/H", 11, FontStyle.Bold,
                new Color(1f, 0.72f, 0.25f), new Vector2(0f, -15.5f), new Vector2(80f, 18f));
            _airspeedNeedleRect = CreateGaugeLayer(g3, "AirspeedNeedle", spNeedleLong, new Vector2(dialSize, dialSize));

            // 4. Altimeter + Recessed VSI Drum
            RectTransform g4 = CreateGaugeRoot(root, "Gauge4_AltimeterVSI", new Vector2(startX + 3 * spacing, bottomY), dialSize);
            CreateGaugeLayer(g4, "AltimeterFace", spAltimeter, new Vector2(dialSize, dialSize));
            _vsiDigitalText = CreateLabel(g4, "VsiDrumText", "+0.0", 11, FontStyle.Bold,
                Color.white, new Vector2(-28.5f, 0f), new Vector2(54f, 18f));
            _altDigitalText = CreateLabel(g4, "AltDrumText", "000 M", 11, FontStyle.Bold,
                new Color(1f, 0.72f, 0.25f), new Vector2(0f, -23.0f), new Vector2(68f, 18f));
            _altShortNeedleRect = CreateGaugeLayer(g4, "AltShortNeedle", spNeedleShort, new Vector2(dialSize, dialSize));
            _altLongNeedleRect = CreateGaugeLayer(g4, "AltLongNeedle", spNeedleLong, new Vector2(dialSize, dialSize));

            // 5. Mechanical Cessna Throttle & Flaps Quadrant (Separated Levers!)
            RectTransform g5 = CreateGaugeRoot(root, "Gauge5_MechanicalQuadrant", new Vector2(startX + 4.05f * spacing, bottomY), dialSize);
            CreateGaugeLayer(g5, "QuadrantFaceplate", spQuadrantPanel, new Vector2(dialSize, dialSize));

            _throttleKnobRect = CreateGaugeLayer(g5, "ThrottleHandleKnob", spKnobThrottle, new Vector2(36f, 18f));
            _flapsKnobRect = CreateGaugeLayer(g5, "FlapsHandleKnob", spKnobFlaps, new Vector2(34f, 17f));

            _gearAnnunciatorText = CreateLabel(g5, "GearLamp", "GEAR GND", 10, FontStyle.Bold,
                new Color(0.35f, 1f, 0.5f), new Vector2(-36f, -62.0f), new Vector2(66f, 16f));
            _brakeAnnunciatorText = CreateLabel(g5, "BrakeLamp", "THR 0%", 10, FontStyle.Bold,
                new Color(1f, 0.75f, 0.25f), new Vector2(36f, -62.0f), new Vector2(66f, 16f));

            // ====================================================================
            // TOP BENDIX/KING SILVER CROWN DME / NAV AVIONICS UNIT
            // ====================================================================
            RectTransform dmeRoot = CreateGaugeRoot(root, "TopBendixKingDME", new Vector2(0f, 1080f - 44f), 1f);
            dmeRoot.anchorMin = new Vector2(0.5f, 1f);
            dmeRoot.anchorMax = new Vector2(0.5f, 1f);
            dmeRoot.anchoredPosition = new Vector2(0f, -38f);
            dmeRoot.sizeDelta = new Vector2(540f, 62f);

            CreateGaugeLayer(dmeRoot, "DmeFaceplate", spNavRadio, new Vector2(540f, 62f));

            _dmeWaypointText = CreateLabel(dmeRoot, "DmeLine1", "NAV WP 1/4  |  FLY THROUGH CHECKPOINT 1 / 4", 13, FontStyle.Bold,
                new Color(1f, 0.62f, 0.18f), new Vector2(0f, 10f), new Vector2(470f, 20f));
            _dmeTelemetryText = CreateLabel(dmeRoot, "DmeLine2", "HDG 000°    BRG 000°    DME 0340 M    CONTRACT $0", 12, FontStyle.Bold,
                new Color(0.45f, 0.95f, 0.60f), new Vector2(0f, -10f), new Vector2(470f, 18f));

            // ====================================================================
            // ANNUNCIATOR ALERTS (STALL & TOUCHDOWN)
            // ====================================================================
            RectTransform stallRect = CreatePanel(root, "StallAnnunciator",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -76f), new Vector2(370f, 32f), new Color(0.72f, 0.08f, 0.08f, 0.95f));
            _stallBannerObj = stallRect.gameObject;
            CreateLabel(stallRect, "StallTxt", "STALL WARNING — LOWER NOSE", 14, FontStyle.Bold, Color.white, Vector2.zero, new Vector2(350f, 26f));
            _stallBannerObj.SetActive(false);

            RectTransform tdRect = CreatePanel(root, "TouchdownAnnunciator",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -114f), new Vector2(520f, 34f), new Color(0.10f, 0.48f, 0.22f, 0.95f));
            _touchdownBannerObj = tdRect.gameObject;
            _touchdownBannerBg = tdRect.GetComponent<Image>();
            _touchdownBannerText = CreateLabel(tdRect, "TdTxt", "TOUCHDOWN: PERFECT", 13, FontStyle.Bold, Color.white, Vector2.zero, new Vector2(500f, 28f));
            _touchdownBannerObj.SetActive(false);
        }

        private static Sprite LoadCrispGaugeSprite(string name)
        {
            Texture2D tex = Resources.Load<Texture2D>($"HUDGauges/{name}");
            if (tex == null) return CreateWhiteSprite();

            // Force crisp trilinear/bilinear filtering and high-anisotropy at runtime so dials never blur
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 8;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private RectTransform CreateGaugeRoot(RectTransform parent, string name, Vector2 anchoredPos, float size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(size, size);
            return rt;
        }

        private RectTransform CreateGaugeLayer(RectTransform parent, string name, Sprite sprite, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;

            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return rt;
        }

        private RectTransform CreatePanel(
            RectTransform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        private Text CreateLabel(RectTransform parent, string name, string text, int fontSize, FontStyle style, Color color, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Text t = go.GetComponent<Text>();
            t.font = _uiFont;
            t.text = text;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }

        private static Sprite _whiteSprite;
        private static Sprite CreateWhiteSprite()
        {
            if (_whiteSprite != null) return _whiteSprite;
            Texture2D tex = new Texture2D(2, 2);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
            return _whiteSprite;
        }
    }
}
