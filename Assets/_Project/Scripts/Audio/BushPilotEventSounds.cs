using BushPilot.Cargo;
using BushPilot.Flight;
using BushPilot.Input;
using BushPilot.Missions;
using UnityEngine;

// Standalone component: never modifies the team's flight/mission scripts.
[DisallowMultipleComponent]
public class BushPilotEventSounds : MonoBehaviour
{
    [Header("Existing flight components")]
    public AircraftController aircraft;
    public FlightInputAdapter flightInput;
    public LandingDetector landingDetector;
    public MissionManager missionManager;

    [Header("Audio clips")]
    public AudioClip flapsMotor;
    public AudioClip checkpointChime;
    public AudioClip stallWarning;
    public AudioClip touchdown;
    public AudioClip crash;
    [Header("Mission polish: auto-loaded from Resources/BushPilotSFX when empty")]
    public AudioClip radioClick;
    public AudioClip cargoDrop;
    public AudioClip payoutSuccess;
    public AudioClip cautionBeep;

    [Header("Levels")]
    [Range(0f, 1f)] public float effectsVolume = 0.7f;
    [Min(0.3f)] public float stallRepeatSeconds = 1.7f;

    private AudioSource _sfx;
    private CargoBay _cargo;
    private CargoDropSystem _drop;
    private FuelSystem _fuel;
    private float _nextCaution;
    private bool _lowFuelPlayed;
    private int _lastCheckpointIndex;
    private bool _wasCrashed;
    private float _nextStallTime;

    private void Awake()
    {
        if (aircraft == null) aircraft = GetComponent<AircraftController>();
        if (flightInput == null) flightInput = GetComponent<FlightInputAdapter>();
        if (landingDetector == null) landingDetector = GetComponent<LandingDetector>();
        if (missionManager == null) missionManager = FindAnyObjectByType<MissionManager>();
        _cargo = GetComponent<CargoBay>();
        _drop = GetComponent<CargoDropSystem>();
        _fuel = GetComponent<FuelSystem>();
        if (radioClick == null) radioClick = Resources.Load<AudioClip>("BushPilotSFX/ptt_click");
        if (cargoDrop == null) cargoDrop = Resources.Load<AudioClip>("BushPilotSFX/cargo_release");
        if (payoutSuccess == null) payoutSuccess = Resources.Load<AudioClip>("BushPilotSFX/payout_success");
        if (cautionBeep == null) cautionBeep = Resources.Load<AudioClip>("BushPilotSFX/caution_beep");

        // Use an independent channel so engine/wind AudioSources stay unchanged.
        _sfx = gameObject.AddComponent<AudioSource>();
        _sfx.playOnAwake = false;
        _sfx.loop = false;
        _sfx.spatialBlend = 0f;
        _sfx.volume = 1f;
    }

    private void OnEnable()
    {
        if (flightInput != null) flightInput.OnFlapsChanged += HandleFlaps;
        if (landingDetector != null) landingDetector.OnTouchdownEvaluated += HandleTouchdown;
        if (_drop != null) _drop.OnCrateDropped += HandleCrateDropped;
        if (_cargo != null)
        {
            _cargo.OnIntegrityDamaged += HandleCargoDamaged;
            _cargo.OnContractSelected += HandleContractSelected;
        }
        if (missionManager != null) missionManager.OnDeliveryCompleted += HandleDeliveryCompleted;
        _lowFuelPlayed = false;
        _lastCheckpointIndex = missionManager != null ? missionManager.CurrentCheckpointIndex : 0;
        _wasCrashed = aircraft != null && aircraft.IsCrashed;
        _nextStallTime = 0f;
    }

    private void OnDisable()
    {
        if (flightInput != null) flightInput.OnFlapsChanged -= HandleFlaps;
        if (landingDetector != null) landingDetector.OnTouchdownEvaluated -= HandleTouchdown;
        if (_drop != null) _drop.OnCrateDropped -= HandleCrateDropped;
        if (_cargo != null)
        {
            _cargo.OnIntegrityDamaged -= HandleCargoDamaged;
            _cargo.OnContractSelected -= HandleContractSelected;
        }
        if (missionManager != null) missionManager.OnDeliveryCompleted -= HandleDeliveryCompleted;
    }

    private void HandleFlaps(int angle)
    {
        Play(flapsMotor);
    }

    public void PlayRadioClick() => Play(radioClick);

    private void HandleCrateDropped(CargoCrate crate) => Play(cargoDrop);
    private void HandleDeliveryCompleted(DeliveryReceipt receipt) => Play(payoutSuccess);
    private void HandleContractSelected(CargoContract contract) => _lowFuelPlayed = false;
    private void HandleCargoDamaged(float integrity)
    {
        if (Time.unscaledTime < _nextCaution) return;
        _nextCaution = Time.unscaledTime + 6f;
        Play(cautionBeep);
    }

    private void HandleTouchdown(LandingGrade grade, float verticalSpeed, float tiltAngle)
    {
        if (grade == LandingGrade.Crash)
        {
            Play(crash);
            _wasCrashed = true; // prevent duplicate crash sound on next Update
        }
        else if (grade != LandingGrade.None)
        {
            Play(touchdown);
        }
    }

    private void Update()
    {
        if (missionManager != null)
        {
            int count = missionManager.CurrentCheckpointIndex;
            if (count > _lastCheckpointIndex) Play(checkpointChime);
            _lastCheckpointIndex = count; // resets don't trigger a chime
        }

        if (aircraft == null) return;
        bool flying = missionManager != null && missionManager.CurrentState != MissionState.Ready
            && missionManager.CurrentState != MissionState.Success && missionManager.CurrentState != MissionState.Failed;
        if (flying && _fuel != null && _fuel.IsLowFuel && !_lowFuelPlayed)
        {
            _lowFuelPlayed = true;
            Play(cautionBeep);
        }
        if (missionManager != null && missionManager.CurrentState == MissionState.Ready) _lowFuelPlayed = false;

        if (aircraft.IsCrashed && !_wasCrashed) Play(crash);
        _wasCrashed = aircraft.IsCrashed;

        if (!aircraft.IsCrashed && aircraft.IsStalling && Time.time >= _nextStallTime)
        {
            Play(stallWarning);
            _nextStallTime = Time.time + stallRepeatSeconds;
        }
        if (!aircraft.IsStalling) _nextStallTime = Time.time;
    }

    private void Play(AudioClip clip)
    {
        if (clip != null && _sfx != null) _sfx.PlayOneShot(clip, effectsVolume);
    }

    // Optional testing without flying. From component's three-dot menu during Play Mode.
    [ContextMenu("TEST: Flaps")]
    private void TestFlaps() { Play(flapsMotor); }
    [ContextMenu("TEST: Checkpoint")]
    private void TestCheckpoint() { Play(checkpointChime); }
    [ContextMenu("TEST: Stall")]
    private void TestStall() { Play(stallWarning); }
    [ContextMenu("TEST: Touchdown")]
    private void TestTouchdown() { Play(touchdown); }
    [ContextMenu("TEST: Crash")]
    private void TestCrash() { Play(crash); }
}
