using BushPilot.Flight;
using BushPilot.Input;
using BushPilot.Missions;
using UnityEngine;

namespace BushPilot.UI
{
    /// <summary>
    /// Updates the MSFS-style analog flight instruments, mechanical throttle/flaps quadrant,
    /// top DME avionics readout, and stall/touchdown annunciators every frame.
    /// Layout creation is delegated to HudLayoutBuilder.
    /// </summary>
    public class PrototypeHUD : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private AircraftController _aircraft;
        [SerializeField] private FlightInputAdapter _input;
        [SerializeField] private LandingDetector _landingDetector;
        [SerializeField] private MissionManager _missionManager;

        private FuelSystem _fuel;
        private WindController _wind;
        private HudWidgets _hud;
        private bool _isVisible = true;

        private void Start()
        {
            ResolveReferences();
            _hud = HudLayoutBuilder.Build(transform);
            if (_hud != null && _hud.Canvas != null) _hud.Canvas.enabled = _isVisible;

            DeliveryContractUI cargoUi = GetComponent<DeliveryContractUI>() ?? gameObject.AddComponent<DeliveryContractUI>();
            cargoUi.SetOverlayVisible(_isVisible);
        }

        public void SetHudVisible(bool visible)
        {
            _isVisible = visible;
            if (_hud != null && _hud.Canvas != null) _hud.Canvas.enabled = visible;
            DeliveryContractUI cargoUi = GetComponent<DeliveryContractUI>();
            if (cargoUi != null) cargoUi.SetOverlayVisible(visible);
        }

        private void ResolveReferences()
        {
            if (_aircraft == null) _aircraft = FindFirstObjectByType<AircraftController>();
            if (_aircraft != null)
            {
                if (_input == null) _input = _aircraft.GetComponent<FlightInputAdapter>();
                if (_landingDetector == null) _landingDetector = _aircraft.GetComponent<LandingDetector>();
                _fuel = _aircraft.GetComponent<FuelSystem>();
                _wind = _aircraft.GetComponent<WindController>();
            }
            if (_missionManager == null) _missionManager = FindFirstObjectByType<MissionManager>();
        }

        private void Update()
        {
            if (_aircraft == null || _hud == null) return;

            UpdateCompassAndDme();
            UpdateFuelAndWindTile();
            UpdateAttitude();
            UpdateAirspeed();
            UpdateAltimeterAndVsi();
            UpdateQuadrantLevers();
            UpdateAlerts();
        }

        private void UpdateFuelAndWindTile()
        {
            if (_fuel != null && _hud.FuelBarFill != null && _hud.FuelPercentText != null)
            {
                float pct = _fuel.FuelPercent;
                _hud.FuelBarFill.rectTransform.sizeDelta = new Vector2(Mathf.Clamp01(pct / 100f) * 100f, 12f);

                Color col = pct > 40f ? new Color(0.28f, 0.90f, 0.46f)
                          : (pct > 20f ? new Color(1f, 0.76f, 0.20f) : new Color(1f, 0.25f, 0.22f));
                _hud.FuelBarFill.color = col;
                _hud.FuelPercentText.color = col;
                _hud.FuelPercentText.text = pct <= 0.1f ? "EMPTY!" : (pct < 20f ? $"LOW {pct:0}%" : $"{pct:0}%");
            }

            if (_wind != null && _hud.WindReadoutText != null)
            {
                _hud.WindReadoutText.text = $"{_wind.CurrentWindKnots:00} KT {_wind.GetWindArrowGlyph()}";
            }
        }

        private void UpdateCompassAndDme()
        {
            float heading = _aircraft.transform.eulerAngles.y;
            if (_hud.CompassDial != null)
                _hud.CompassDial.localRotation = Quaternion.Euler(0f, 0f, heading);

            if (_missionManager == null) return;

            Transform target = _missionManager.ActiveTargetTransform;
            if (target != null)
            {
                Vector3 toTarget = target.position - _aircraft.transform.position;
                Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z);
                float bearing = flatDir.sqrMagnitude > 0.1f ? Quaternion.LookRotation(flatDir).eulerAngles.y : heading;

                if (_hud.CompassWaypointBug != null)
                    _hud.CompassWaypointBug.localRotation = Quaternion.Euler(0f, 0f, -Mathf.DeltaAngle(heading, bearing));

                string legCode = _missionManager.CurrentState == MissionState.AirdropApproach
                    ? "AIRDROP"
                    : (_missionManager.CurrentCheckpointIndex < _missionManager.TotalCheckpoints
                        ? $"WP {_missionManager.CurrentCheckpointIndex + 1}/{_missionManager.TotalCheckpoints}"
                        : "ILS RWY");

                string windStr = _wind != null ? $"WIND {_wind.CurrentWindKnots:00}KT {_wind.GetWindArrowGlyph()}" : "WIND CALM";
                string fuelStr = _fuel != null
                    ? (_fuel.IsLowFuel ? $"<color=#FF5555>FUEL {_fuel.FuelPercent:0}%</color>" : $"FUEL {_fuel.FuelPercent:0}%")
                    : "FUEL 100%";

                _hud.DmeLine1.text = $"{legCode}  |  {_missionManager.StatusMessage.ToUpperInvariant()}";
                _hud.DmeLine2.text = $"HDG {heading:000}°  DME {toTarget.magnitude:0000}M  {windStr}  {fuelStr}  ${_missionManager.TotalBankBalance}";
            }
            else
            {
                _hud.DmeLine1.text = _missionManager.StatusMessage.ToUpperInvariant();
                _hud.DmeLine2.text = $"HDG {heading:000}°   BANK ${_missionManager.TotalBankBalance}";
            }
        }

        private void UpdateAttitude()
        {
            if (_hud.AttitudeBall == null) return;
            float pitchPx = Mathf.Clamp(_aircraft.CurrentPitchAngle * 1.45f, -36f, 36f);
            _hud.AttitudeBall.anchoredPosition = new Vector2(0f, pitchPx);
            _hud.AttitudeBall.localRotation = Quaternion.Euler(0f, 0f, -_aircraft.CurrentRollAngle);
        }

        private void UpdateAirspeed()
        {
            if (_hud.AirspeedNeedle != null)
            {
                float knots = _aircraft.SpeedKmh * 0.62f;
                float angleCW = Mathf.Clamp(knots / 200f, 0f, 1.05f) * 315f;
                _hud.AirspeedNeedle.localRotation = Quaternion.Euler(0f, 0f, -angleCW);
            }
            if (_hud.AirspeedDigital != null)
                _hud.AirspeedDigital.text = $"{_aircraft.SpeedKmh:000} KM/H";
        }

        private void UpdateAltimeterAndVsi()
        {
            float alt = Mathf.Max(0f, _aircraft.Altitude);
            if (_hud.AltLongNeedle != null)
                _hud.AltLongNeedle.localRotation = Quaternion.Euler(0f, 0f, -(alt % 100f) / 100f * 360f);
            if (_hud.AltShortNeedle != null)
                _hud.AltShortNeedle.localRotation = Quaternion.Euler(0f, 0f, -(alt % 1000f) / 1000f * 360f);
            if (_hud.AltDigital != null)
                _hud.AltDigital.text = $"{alt:000} M";

            if (_hud.VsiDigital != null)
            {
                float vsi = _aircraft.VerticalSpeed;
                string sign = vsi >= 0.05f ? "+" : "";
                string col = Mathf.Abs(vsi) <= 2.2f ? "#55FF88" : (Mathf.Abs(vsi) <= 4.5f ? "#FFCC33" : "#FF5555");
                _hud.VsiDigital.text = $"<color={col}>{sign}{vsi:F1}</color>";
            }
        }

        private void UpdateQuadrantLevers()
        {
            float throttle = _input != null ? _input.Throttle : 0f;
            if (_hud.ThrottleKnob != null)
                _hud.ThrottleKnob.anchoredPosition = new Vector2(-38.8f, Mathf.Lerp(-38.7f, 48.7f, throttle));

            if (_hud.FlapsKnob != null)
            {
                int flapIdx = _input != null ? _input.FlapIndex : 0;
                float targetY = flapIdx == 0 ? 41f : (flapIdx == 1 ? 5f : -31f);
                _hud.FlapsKnob.anchoredPosition = Vector2.Lerp(_hud.FlapsKnob.anchoredPosition, new Vector2(30f, targetY), 14f * Time.deltaTime);
            }

            if (_hud.GearAnnunciator != null)
                _hud.GearAnnunciator.text = _aircraft.IsGrounded ? "<color=#55FF77>GEAR GND</color>" : "<color=#55CCFF>IN FLIGHT</color>";

            if (_hud.BrakeAnnunciator != null)
            {
                bool brk = _input != null && _input.IsBraking;
                _hud.BrakeAnnunciator.text = brk ? "<color=#FF4444>BRAKE ON</color>" : $"<color=#FFBB44>THR {throttle * 100f:0}%</color>";
            }
        }

        private void UpdateAlerts()
        {
            bool stall = _aircraft.IsStalling && !_aircraft.IsCrashed;
            if (_hud.StallBanner != null && _hud.StallBanner.activeSelf != stall)
                _hud.StallBanner.SetActive(stall);

            if (_landingDetector == null || _hud.TouchdownBanner == null) return;

            LandingGrade grade = _landingDetector.LastTouchdownGrade;
            bool showTd = grade != LandingGrade.None;
            if (_hud.TouchdownBanner.activeSelf != showTd) _hud.TouchdownBanner.SetActive(showTd);
            if (!showTd) return;

            _hud.TouchdownBannerBg.color = grade switch
            {
                LandingGrade.Perfect => new Color(0.08f, 0.48f, 0.22f, 0.94f),
                LandingGrade.Good => new Color(0.12f, 0.38f, 0.62f, 0.94f),
                LandingGrade.Hard => new Color(0.65f, 0.38f, 0.06f, 0.94f),
                _ => new Color(0.62f, 0.10f, 0.10f, 0.96f)
            };

            _hud.TouchdownBannerText.text = grade == LandingGrade.Crash
                ? $"CRASHED — {_landingDetector.LastCrashReason}  (PRESS [T] TO RETRY)"
                : $"TOUCHDOWN: {grade.ToString().ToUpperInvariant()}  (V/S: {_landingDetector.LastTouchdownVerticalSpeed:F1} M/S | BANK: {_landingDetector.LastTouchdownAngle:F0}°)";
        }
    }
}
