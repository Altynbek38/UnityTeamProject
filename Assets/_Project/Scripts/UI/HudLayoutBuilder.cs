using UnityEngine;
using UnityEngine.UI;

namespace BushPilot.UI
{
    /// <summary>
    /// Holds direct references to all dynamic MSFS instrument needles, drums, levers, and annunciators.
    /// </summary>
    public class HudWidgets
    {
        public Canvas Canvas;
        public RectTransform CompassDial;
        public RectTransform CompassWaypointBug;
        public RectTransform AttitudeBall;
        public RectTransform AirspeedNeedle;
        public Text AirspeedDigital;
        public RectTransform AltLongNeedle;
        public RectTransform AltShortNeedle;
        public Text AltDigital;
        public Text VsiDigital;
        public RectTransform ThrottleKnob;
        public RectTransform FlapsKnob;
        public Text GearAnnunciator;
        public Text BrakeAnnunciator;
        public Text DmeLine1;
        public Text DmeLine2;
        public Image FuelBarFill;
        public Text FuelPercentText;
        public Text WindReadoutText;
        public GameObject StallBanner;
        public GameObject TouchdownBanner;
        public Image TouchdownBannerBg;
        public Text TouchdownBannerText;
    }

    /// <summary>
    /// Builds the authentic Cessna 172 / MSFS 4-gauge analog cluster, mechanical Throttle/Flaps quadrant,
    /// top Bendix/King DME nav radio, and warning annunciators.
    /// </summary>
    public static class HudLayoutBuilder
    {
        public static HudWidgets Build(Transform parent)
        {
            Transform existing = parent.Find("BushPilot_AviationHUD_Canvas");
            if (existing != null) Object.Destroy(existing.gameObject);

            Font font = HudElementFactory.ResolveAviationFont();
            Canvas canvas = HudElementFactory.CreateOverlayCanvas(parent, "BushPilot_AviationHUD_Canvas", 100);
            RectTransform root = canvas.GetComponent<RectTransform>();

            HudWidgets w = new HudWidgets { Canvas = canvas };
            BuildInstrumentCluster(root, font, w);
            BuildTopDmeRadio(root, font, w);
            BuildAlerts(root, font, w);
            return w;
        }

        private static void BuildInstrumentCluster(RectTransform root, Font font, HudWidgets w)
        {
            Sprite spCompassDial = HudElementFactory.LoadCrispGaugeSprite("gauge_compass_dial");
            Sprite spCompassOverlay = HudElementFactory.LoadCrispGaugeSprite("gauge_compass_overlay");
            Sprite spCompassBug = HudElementFactory.LoadCrispGaugeSprite("gauge_compass_bug");
            Sprite spAttBall = HudElementFactory.LoadCrispGaugeSprite("gauge_attitude_ball");
            Sprite spAttOverlay = HudElementFactory.LoadCrispGaugeSprite("gauge_attitude_overlay");
            Sprite spAirspeed = HudElementFactory.LoadCrispGaugeSprite("gauge_airspeed_face");
            Sprite spAltimeter = HudElementFactory.LoadCrispGaugeSprite("gauge_altimeter_face");
            Sprite spNeedleLong = HudElementFactory.LoadCrispGaugeSprite("gauge_needle_long");
            Sprite spNeedleShort = HudElementFactory.LoadCrispGaugeSprite("gauge_needle_short");
            Sprite spQuadrant = HudElementFactory.LoadCrispGaugeSprite("gauge_quadrant_panel");
            Sprite spKnobThr = HudElementFactory.LoadCrispGaugeSprite("gauge_knob_throttle");
            Sprite spKnobFlp = HudElementFactory.LoadCrispGaugeSprite("gauge_knob_flaps");

            const float dialSize = 160f;
            const float spacing = 168f;
            const float startX = -2.0f * spacing;
            const float bottomY = 92f;
            Vector2 dialVec = new Vector2(dialSize, dialSize);

            // 0. Dedicated Aviation Fuel & Wind Sub-Panel (Left of Compass — immediately visible!)
            RectTransform fuelTile = HudElementFactory.CreatePanel(
                root, "Gauge0_FuelAndWind", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(startX - 0.96f * spacing, bottomY), new Vector2(132f, 152f), new Color(0.08f, 0.10f, 0.13f, 0.94f));
            HudElementFactory.CreateLabel(fuelTile, font, "FuelTitle", "FUEL TANK", 11, FontStyle.Bold, new Color(0.75f, 0.82f, 0.90f), new Vector2(0f, 56f), new Vector2(116f, 18f));
            w.FuelPercentText = HudElementFactory.CreateLabel(fuelTile, font, "FuelPct", "100%", 18, FontStyle.Bold, new Color(0.35f, 1f, 0.52f), new Vector2(0f, 34f), new Vector2(116f, 24f));

            RectTransform barBg = HudElementFactory.CreatePanel(
                fuelTile, "FuelBarBg", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 6f), new Vector2(104f, 16f), new Color(0.16f, 0.19f, 0.24f, 1f));
            RectTransform barFill = HudElementFactory.CreatePanel(
                barBg, "FuelBarFill", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(2f, 0f), new Vector2(100f, 12f), new Color(0.28f, 0.88f, 0.44f, 1f));
            w.FuelBarFill = barFill.GetComponent<Image>();

            HudElementFactory.CreateLabel(fuelTile, font, "FuelHint", "65% THR = ECO", 9, FontStyle.Normal, new Color(0.60f, 0.68f, 0.76f), new Vector2(0f, -14f), new Vector2(116f, 14f));
            HudElementFactory.CreateLabel(fuelTile, font, "WindTitle", "WIND", 10, FontStyle.Bold, new Color(0.75f, 0.82f, 0.90f), new Vector2(0f, -38f), new Vector2(116f, 16f));
            w.WindReadoutText = HudElementFactory.CreateLabel(fuelTile, font, "WindVal", "09 KT ↗", 13, FontStyle.Bold, new Color(0.45f, 0.88f, 1f), new Vector2(0f, -56f), new Vector2(116f, 20f));

            // 1. Compass / Directional Gyro
            RectTransform g1 = HudElementFactory.CreateGaugeRoot(root, "Gauge1_Compass", new Vector2(startX, bottomY), dialSize);
            w.CompassDial = HudElementFactory.CreateGaugeLayer(g1, "CompassDial", spCompassDial, dialVec);
            w.CompassWaypointBug = HudElementFactory.CreateGaugeLayer(g1, "WaypointBug", spCompassBug, dialVec);
            HudElementFactory.CreateGaugeLayer(g1, "CompassOverlay", spCompassOverlay, dialVec);

            // 2. Attitude Horizon
            RectTransform g2 = HudElementFactory.CreateGaugeRoot(root, "Gauge2_Attitude", new Vector2(startX + spacing, bottomY), dialSize);
            GameObject maskObj = new GameObject("AttitudeMask", typeof(RectTransform), typeof(Image), typeof(Mask));
            maskObj.transform.SetParent(g2, false);
            RectTransform maskRect = maskObj.GetComponent<RectTransform>();
            maskRect.sizeDelta = dialVec * 0.88f;
            maskObj.GetComponent<Image>().sprite = spCompassDial;
            maskObj.GetComponent<Mask>().showMaskGraphic = false;
            w.AttitudeBall = HudElementFactory.CreateGaugeLayer(maskRect, "AttitudeBall", spAttBall, dialVec * 1.18f);
            HudElementFactory.CreateGaugeLayer(g2, "AttitudeOverlay", spAttOverlay, dialVec);

            // 3. Airspeed
            RectTransform g3 = HudElementFactory.CreateGaugeRoot(root, "Gauge3_Airspeed", new Vector2(startX + 2f * spacing, bottomY), dialSize);
            HudElementFactory.CreateGaugeLayer(g3, "AirspeedFace", spAirspeed, dialVec);
            w.AirspeedDigital = HudElementFactory.CreateLabel(g3, font, "SpeedDrum", "000 KM/H", 11, FontStyle.Bold, new Color(1f, 0.72f, 0.25f), new Vector2(0f, -15.5f), new Vector2(80f, 18f));
            w.AirspeedNeedle = HudElementFactory.CreateGaugeLayer(g3, "AirspeedNeedle", spNeedleLong, dialVec);

            // 4. Altimeter + VSI Drum
            RectTransform g4 = HudElementFactory.CreateGaugeRoot(root, "Gauge4_AltimeterVSI", new Vector2(startX + 3f * spacing, bottomY), dialSize);
            HudElementFactory.CreateGaugeLayer(g4, "AltimeterFace", spAltimeter, dialVec);
            w.VsiDigital = HudElementFactory.CreateLabel(g4, font, "VsiDrum", "+0.0", 11, FontStyle.Bold, Color.white, new Vector2(-28.5f, 0f), new Vector2(54f, 18f));
            w.AltDigital = HudElementFactory.CreateLabel(g4, font, "AltDrum", "000 M", 11, FontStyle.Bold, new Color(1f, 0.72f, 0.25f), new Vector2(0f, -23f), new Vector2(68f, 18f));
            w.AltShortNeedle = HudElementFactory.CreateGaugeLayer(g4, "AltShortNeedle", spNeedleShort, dialVec);
            w.AltLongNeedle = HudElementFactory.CreateGaugeLayer(g4, "AltLongNeedle", spNeedleLong, dialVec);

            // 5. Mechanical Throttle & Flaps Quadrant
            RectTransform g5 = HudElementFactory.CreateGaugeRoot(root, "Gauge5_Quadrant", new Vector2(startX + 4.05f * spacing, bottomY), dialSize);
            HudElementFactory.CreateGaugeLayer(g5, "QuadrantFace", spQuadrant, dialVec);
            w.ThrottleKnob = HudElementFactory.CreateGaugeLayer(g5, "ThrottleKnob", spKnobThr, new Vector2(36f, 18f));
            w.FlapsKnob = HudElementFactory.CreateGaugeLayer(g5, "FlapsKnob", spKnobFlp, new Vector2(34f, 17f));
            w.GearAnnunciator = HudElementFactory.CreateLabel(g5, font, "GearLamp", "GEAR GND", 10, FontStyle.Bold, new Color(0.35f, 1f, 0.5f), new Vector2(-36f, -62f), new Vector2(66f, 16f));
            w.BrakeAnnunciator = HudElementFactory.CreateLabel(g5, font, "BrakeLamp", "THR 0%", 10, FontStyle.Bold, new Color(1f, 0.75f, 0.25f), new Vector2(36f, -62f), new Vector2(66f, 16f));
        }

        private static void BuildTopDmeRadio(RectTransform root, Font font, HudWidgets w)
        {
            Sprite spNavRadio = HudElementFactory.LoadCrispGaugeSprite("gauge_nav_radio");
            RectTransform dmeRoot = HudElementFactory.CreatePanel(
                root, "TopBendixKingDME", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -8f), new Vector2(560f, 62f), Color.clear);
            HudElementFactory.CreateGaugeLayer(dmeRoot, "DmeFaceplate", spNavRadio, new Vector2(560f, 62f));

            w.DmeLine1 = HudElementFactory.CreateLabel(dmeRoot, font, "DmeLine1", "NAV READY", 13, FontStyle.Bold, new Color(1f, 0.62f, 0.18f), new Vector2(0f, 10f), new Vector2(510f, 20f));
            w.DmeLine2 = HudElementFactory.CreateLabel(dmeRoot, font, "DmeLine2", "HDG 000°", 12, FontStyle.Bold, new Color(0.45f, 0.95f, 0.60f), new Vector2(0f, -10f), new Vector2(510f, 18f));
        }

        private static void BuildAlerts(RectTransform root, Font font, HudWidgets w)
        {
            RectTransform stallRect = HudElementFactory.CreatePanel(
                root, "StallAnnunciator", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -76f), new Vector2(370f, 32f), new Color(0.72f, 0.08f, 0.08f, 0.95f));
            HudElementFactory.CreateLabel(stallRect, font, "StallTxt", "STALL WARNING — LOWER NOSE", 14, FontStyle.Bold, Color.white, Vector2.zero, new Vector2(350f, 26f));
            w.StallBanner = stallRect.gameObject;
            w.StallBanner.SetActive(false);

            RectTransform tdRect = HudElementFactory.CreatePanel(
                root, "TouchdownAnnunciator", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -114f), new Vector2(540f, 34f), new Color(0.10f, 0.48f, 0.22f, 0.95f));
            w.TouchdownBanner = tdRect.gameObject;
            w.TouchdownBannerBg = tdRect.GetComponent<Image>();
            w.TouchdownBannerText = HudElementFactory.CreateLabel(tdRect, font, "TdTxt", "TOUCHDOWN: PERFECT", 13, FontStyle.Bold, Color.white, Vector2.zero, new Vector2(520f, 28f));
            w.TouchdownBanner.SetActive(false);
        }
    }
}
