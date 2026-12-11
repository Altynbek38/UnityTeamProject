using System;
using System.Collections.Generic;
using BushPilot.Cargo;
using BushPilot.Flight;
using BushPilot.Missions;
using UnityEngine;
using UnityEngine.UI;

namespace BushPilot.UI
{
    /// <summary>A short, non-blocking aviation radio feed, powered by existing gameplay events.</summary>
    [DisallowMultipleComponent]
    public sealed class PilotRadioComms : MonoBehaviour
    {
        private struct Transmission
        {
            public string Message;
            public bool Urgent;
            public Transmission(string message, bool urgent) { Message = message; Urgent = urgent; }
        }

        private readonly Queue<Transmission> _pending = new Queue<Transmission>();
        private AircraftController _aircraft;
        private CargoBay _cargo;
        private CargoDropSystem _drop;
        private FuelSystem _fuel;
        private MissionManager _mission;
        private BushPilotEventSounds _sound;
        private FlightRandomEvents _randomEvents;
        private RectTransform _panel;
        private CanvasGroup _group;
        private Text _message;
        private Text _channel;
        private Image _stripe;
        private float _shownUntil;
        private float _nextDamageRadio;
        private float _nextNitroRadio;
        private bool _fuelCautioned;
        private bool _dropCautioned;
        private MissionState _lastState = MissionState.Ready;

        private void Start()
        {
            _aircraft = FindAnyObjectByType<AircraftController>();
            _mission = FindAnyObjectByType<MissionManager>();
            if (_aircraft != null)
            {
                _cargo = _aircraft.GetComponent<CargoBay>();
                _drop = _aircraft.GetComponent<CargoDropSystem>();
                _fuel = _aircraft.GetComponent<FuelSystem>();
                _sound = _aircraft.GetComponent<BushPilotEventSounds>() ?? _aircraft.gameObject.AddComponent<BushPilotEventSounds>();
            }
            _randomEvents = GetComponent<FlightRandomEvents>();
            if (_cargo != null) _cargo.OnIntegrityDamaged += OnCargoDamaged;
            if (_mission != null) _mission.OnDeliveryCompleted += OnDeliveryCompleted;
            if (_randomEvents != null) _randomEvents.OnUrgentBonus += OnUrgentBonus;
            if (_mission != null) _lastState = _mission.CurrentState;
            BuildOverlay();
        }

        private void OnDestroy()
        {
            if (_cargo != null) _cargo.OnIntegrityDamaged -= OnCargoDamaged;
            if (_mission != null) _mission.OnDeliveryCompleted -= OnDeliveryCompleted;
            if (_randomEvents != null) _randomEvents.OnUrgentBonus -= OnUrgentBonus;
        }

        private void Update()
        {
            if (_mission != null && _aircraft != null)
            {
                MissionState state = _mission.CurrentState;
                if (state == MissionState.Ready && _lastState != MissionState.Ready)
                {
                    _fuelCautioned = _dropCautioned = false;
                    _pending.Clear();
                    _shownUntil = 0f;
                }
                if (state == MissionState.Flying && _lastState == MissionState.Ready)
                    Transmit(TakeoffGreeting(), false);
                _lastState = state;

                bool flying = state != MissionState.Ready && state != MissionState.Success && state != MissionState.Failed;
                if (flying && _cargo != null && _cargo.ActiveContract != null)
                {
                    if (!_dropCautioned && _drop != null && _drop.CanDropNow && _drop.DistanceToDropZone < 350f)
                    {
                        _dropCautioned = true;
                        Transmit("CAMP ALPHA: Orange smoke in sight. Check speed, then release [G].", false);
                    }
                    if (_cargo.ActiveContract.IsVolatile && Mathf.Abs(_aircraft.CurrentRollAngle) >= 38f
                        && Time.unscaledTime >= _nextNitroRadio)
                    {
                        _nextNitroRadio = Time.unscaledTime + 5f;
                        Transmit("HAZMAT: Unstable load! LEVEL WINGS — limit bank to 48 degrees!", true);
                    }
                    if (!_fuelCautioned && _fuel != null && _fuel.IsLowFuel)
                    {
                        _fuelCautioned = true;
                        Transmit("FUEL CAUTION: Below 20%. Reduce power; plan your approach.", true);
                    }
                }
            }

            if (_panel == null) return;
            if (_shownUntil <= Time.unscaledTime && _pending.Count > 0 && _aircraft != null && !_aircraft.IsControlsLocked) PlayNext();
            bool visible = Time.unscaledTime < _shownUntil && _aircraft != null && !_aircraft.IsControlsLocked;
            float fade = visible ? Mathf.Clamp01((_shownUntil - Time.unscaledTime) / 0.55f) : 0f;
            _group.alpha = Mathf.MoveTowards(_group.alpha, fade, Time.unscaledDeltaTime * 4.5f);
            Vector2 target = visible ? new Vector2(-26f, -116f) : new Vector2(40f, -116f);
            _panel.anchoredPosition = Vector2.Lerp(_panel.anchoredPosition, target, Time.unscaledDeltaTime * 10f);
        }

        public void Transmit(string content, bool urgent = false)
        {
            if (string.IsNullOrWhiteSpace(content)) return;
            if (urgent)
            {
                _pending.Clear();
                _pending.Enqueue(new Transmission(content, true));
                _shownUntil = 0f;
            }
            else if (_pending.Count < 3) _pending.Enqueue(new Transmission(content, false));
        }

        private void PlayNext()
        {
            Transmission t = _pending.Dequeue();
            _message.text = t.Message;
            _channel.text = t.Urgent ? "  SKYWAY / PRIORITY ALERT" : "  SKYWAY / VHF 118.50";
            _stripe.color = t.Urgent ? new Color(1f, .36f, .22f) : MenuUiFactory.Gold;
            _shownUntil = Time.unscaledTime + (t.Urgent ? 5.6f : 4.4f);
            _sound?.PlayRadioClick();
        }

        private string TakeoffGreeting()
        {
            CargoContract c = _cargo != null ? _cargo.ActiveContract : null;
            if (c == null) return "VALLEY TOWER: Departure approved. Have a safe flight!";
            if (c.IsVolatile) return "HAZMAT: Nitro armed. Keep bank under 48 degrees and land gently.";
            if (c.IsStormy) return "WEATHER: Severe crosswinds ahead. Watch your instruments.";
            if (c.IsLakeRecon) return "SURVEY: Fly over Timber Lake below 68m for a three-second photo scan.";
            if (c.RequiresAirdrop) return "CAMP ALPHA: Watch for orange smoke. Release cargo with [G].";
            if (c.weightKg >= 160f) return "DISPATCH: Heavy generator aboard. Manage speed and climb carefully.";
            return "VALLEY TOWER: Fragile medical cargo. Keep the aircraft smooth, pilot.";
        }

        private void OnCargoDamaged(float integrity)
        {
            if (Time.unscaledTime < _nextDamageRadio) return;
            _nextDamageRadio = Time.unscaledTime + 5f;
            Transmit($"CARGO WARNING: Load shifted — integrity {integrity:0}%.", true);
        }

        private void OnUrgentBonus(string message) => Transmit(message, false);

        private void OnDeliveryCompleted(DeliveryReceipt r) =>
            Transmit($"TOWER: {r.LandingGrade} landing confirmed. ${r.TotalPayout:N0} credited. Great work!", false);

        private void BuildOverlay()
        {
            Canvas canvas = HudElementFactory.CreateOverlayCanvas(transform, "SkywayRadioCanvas", 125);
            RectTransform root = canvas.GetComponent<RectTransform>();
            _panel = HudElementFactory.CreatePanel(root, "VHF_Transmission", Vector2.one, Vector2.one,
                new Vector2(40f, -116f), new Vector2(642f, 88f), new Color(.035f, .055f, .084f, .94f));
            _group = _panel.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _stripe = HudElementFactory.CreatePanel(_panel, "SignalStripe", new Vector2(0f, .5f), new Vector2(0f, .5f),
                new Vector2(0f, 0f), new Vector2(5f, 88f), MenuUiFactory.Gold).GetComponent<Image>();
            Font font = MenuUiFactory.GetCrispFont();
            _channel = MenuUiFactory.CreateCrispText(_panel, "Channel", "  SKYWAY / VHF 118.50", 13,
                MenuUiFactory.Gold, new Vector2(.5f, 1f), new Vector2(4f, -18f), new Vector2(602f, 24f), FontStyle.Bold);
            _message = MenuUiFactory.CreateCrispText(_panel, "Transmission", "", 17,
                MenuUiFactory.Cream, new Vector2(.5f, .5f), new Vector2(4f, -10f), new Vector2(602f, 43f));
            _message.horizontalOverflow = HorizontalWrapMode.Wrap;
            _message.verticalOverflow = VerticalWrapMode.Truncate;
        }
    }
}
