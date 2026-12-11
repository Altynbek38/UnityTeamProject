using System;
using System.Collections.Generic;
using BushPilot.Cargo;
using BushPilot.Flight;
using BushPilot.Progression;
using BushPilot.VFX;
using UnityEngine;

namespace BushPilot.Missions
{
    public enum MissionState
    {
        Ready = 0,
        Flying = 1,
        AirdropApproach = 2,
        ApproachLanding = 3,
        Success = 4,
        Failed = 5
    }

    /// <summary>
    /// State machine coordinating multi-airstrip legs (A -> B -> C -> D), checkpoints,
    /// special contract rules (Airdrop, Volatile Nitro, Storm IFR, Lake Recon), and delivery payouts.
    /// </summary>
    public class MissionManager : MonoBehaviour
    {
        [Header("Mission Configuration")]
        [SerializeField] private string _missionTitle = "Skyway Valley Deliveries";
        [SerializeField] private List<Checkpoint> _checkpoints = new List<Checkpoint>();
        [SerializeField] private LandingZone _destinationRunway;

        [Header("References")]
        [SerializeField] private AircraftController _aircraft;
        [SerializeField] private LandingDetector _landingDetector;

        private AirstripNetwork _network;
        private CargoBay _cargoBay;
        private CargoDropSystem _dropSystem;
        private WeatherSystem _weather;
        private PapiLightsController _papi;
        private LandingGrade _pendingDropLandingGrade = LandingGrade.None;
        private LandingZone _pendingDropLandingZone;

        public string MissionTitle => _missionTitle;
        public MissionState CurrentState { get; private set; } = MissionState.Ready;
        public int CurrentCheckpointIndex { get; private set; }
        public int TotalCheckpoints => _checkpoints != null ? _checkpoints.Count : 0;
        public int EarnedReward { get; private set; }
        public int TotalBankBalance => PilotProgression.BankBalance;
        public DeliveryReceipt LastReceipt { get; private set; }
        public string StatusMessage { get; private set; } = "Select a Contract on the Dispatch Map!";
        public AirstripNetwork Network => _network;
        public LandingZone DestinationRunway => _destinationRunway;

        public event Action<DeliveryReceipt> OnDeliveryCompleted;

        public Transform ActiveTargetTransform
        {
            get
            {
                if (_checkpoints != null && CurrentCheckpointIndex < _checkpoints.Count && _checkpoints[CurrentCheckpointIndex] != null)
                    return _checkpoints[CurrentCheckpointIndex].transform;

                if (NeedsAirdropNow && _dropSystem != null && _dropSystem.ActiveDropZone != null)
                    return _dropSystem.ActiveDropZone.transform;

                return _destinationRunway != null ? _destinationRunway.transform : null;
            }
        }

        private bool NeedsAirdropNow =>
            _cargoBay != null && _cargoBay.ActiveContract != null
            && _cargoBay.ActiveContract.RequiresAirdrop && !_cargoBay.IsAirdropDropped;

        private void Start()
        {
            _network = GetComponent<AirstripNetwork>() ?? gameObject.AddComponent<AirstripNetwork>();
            _weather = FindAnyObjectByType<WeatherSystem>() ?? gameObject.AddComponent<WeatherSystem>();
            if (_aircraft == null) _aircraft = FindAnyObjectByType<AircraftController>();

            if (_aircraft != null)
            {
                if (_landingDetector == null) _landingDetector = _aircraft.GetComponent<LandingDetector>();
                _cargoBay = _aircraft.GetComponent<CargoBay>();
                _dropSystem = _aircraft.GetComponent<CargoDropSystem>();
                _papi = _aircraft.GetComponent<PapiLightsController>();
            }

            if (_landingDetector != null)
            {
                _landingDetector.OnTouchdownEvaluated += HandleTouchdownEvaluated;
                _landingDetector.OnLandingConfirmed += HandleLandingConfirmed;
            }
            if (_dropSystem != null) _dropSystem.OnCrateDropped += HandleCrateDropped;
            if (_cargoBay != null)
            {
                _cargoBay.OnContractSelected += HandleContractSelected;
                _cargoBay.OnVolatileDetonated += HandleVolatileExplosion;
                _cargoBay.OnAirdropScored += HandleCrateLanded;
            }

            ResetMission();
        }

        private void OnDestroy()
        {
            if (_landingDetector != null)
            {
                _landingDetector.OnTouchdownEvaluated -= HandleTouchdownEvaluated;
                _landingDetector.OnLandingConfirmed -= HandleLandingConfirmed;
            }
            if (_dropSystem != null) _dropSystem.OnCrateDropped -= HandleCrateDropped;
            if (_cargoBay != null)
            {
                _cargoBay.OnContractSelected -= HandleContractSelected;
                _cargoBay.OnVolatileDetonated -= HandleVolatileExplosion;
                _cargoBay.OnAirdropScored -= HandleCrateLanded;
            }
        }

        private void Update()
        {
            if (_aircraft != null && !_aircraft.IsControlsLocked && _aircraft.Input != null && _aircraft.Input.ResetPressed)
            {
                // Abandoning a flight intentionally must not protect a winning streak.
                if (CurrentState == MissionState.Flying || CurrentState == MissionState.AirdropApproach ||
                    CurrentState == MissionState.ApproachLanding)
                    PilotProgression.ResetStreak();
                _cargoBay?.ResetCargo();
                ResetMission();
                return;
            }

            if (_aircraft != null && _aircraft.IsCrashed && CurrentState != MissionState.Failed &&
                CurrentState != MissionState.Success)
            {
                CurrentState = MissionState.Failed;
                PilotProgression.ResetStreak();
                _cargoBay?.StopTimer();
                StatusMessage = "AIRCRAFT LOST. Press [T] to retry.";
                return;
            }

            if (CurrentState == MissionState.Ready && _aircraft != null && !_aircraft.IsGrounded)
            {
                CurrentState = MissionState.Flying;
                UpdateStatusPrompt();
            }
        }

        /// <summary>
        /// Launches the currently selected contract from the pilot's CURRENT airstrip to the target airstrip.
        /// </summary>
        public void LaunchSelectedContract(int destinationAirstripIndex)
        {
            CargoContract selected = _cargoBay != null ? _cargoBay.ActiveContract : null;
            if (selected == null || !PilotProgression.CanLaunchContract(selected.contractId))
            {
                StatusMessage = "CONTRACT LOCKED — finish earlier deliveries first.";
                return;
            }
            // Leaving a started flight without completing it breaks the streak.
            if (CurrentState == MissionState.Flying || CurrentState == MissionState.AirdropApproach ||
                CurrentState == MissionState.ApproachLanding)
                PilotProgression.ResetStreak();

            if (_network != null)
            {
                LandingZone newDest = _network.ConfigureFlightLeg(destinationAirstripIndex, _aircraft, _checkpoints);
                if (newDest != null)
                {
                    _destinationRunway = newDest;
                    _papi?.RetargetRunway(_destinationRunway);
                }
            }

            // An old falling crate must never credit the next flight.
            _dropSystem?.ClearActiveCrate();
            // A generated drop camp follows the destination on the next leg;
            // hand-built level-design camps remain untouched.
            _dropSystem?.RefreshDropZoneForMission(this);

            CargoContract active = _cargoBay != null ? _cargoBay.ActiveContract : null;
            _weather?.SetWeather(active != null && active.IsStormy);

            // Auto-refuel free at home hub Valley Base (index 0); keep fuel state at remote outposts
            if (_network != null && _network.CurrentAirstripIndex == 0)
                _aircraft?.GetComponent<FuelSystem>()?.Refill();

            _aircraft?.GetComponent<LandingDetector>()?.ResetLandingState();
            _cargoBay?.ResetCargo();
            ResetMission();
        }

        public void ResetMission()
        {
            CurrentState = MissionState.Ready;
            CurrentCheckpointIndex = 0;
            EarnedReward = 0;
            _pendingDropLandingGrade = LandingGrade.None;
            _pendingDropLandingZone = null;

            for (int i = 0; i < _checkpoints.Count; i++)
            {
                if (_checkpoints[i] != null)
                {
                    _checkpoints[i].Initialize(i, OnCheckpointPassed);
                    _checkpoints[i].SetCheckpointState(i == 0, false);
                }
            }
            UpdateStatusPrompt();
        }

        private void HandleContractSelected(CargoContract contract) => UpdateStatusPrompt();

        private void OnCheckpointPassed(Checkpoint passed)
        {
            if (passed.OrderIndex != CurrentCheckpointIndex) return;
            passed.SetCheckpointState(false, true);
            CurrentCheckpointIndex++;

            if (CurrentCheckpointIndex < _checkpoints.Count)
            {
                CurrentState = MissionState.Flying;
                _checkpoints[CurrentCheckpointIndex]?.SetCheckpointState(true, false);
            }
            else
            {
                CurrentState = NeedsAirdropNow ? MissionState.AirdropApproach : MissionState.ApproachLanding;
            }
            UpdateStatusPrompt();
        }

        private void HandleCrateLanded(float distanceMeters, string gradeLabel)
        {
            if (_pendingDropLandingZone == null || CurrentState == MissionState.Failed) return;
            LandingZone pendingZone = _pendingDropLandingZone;
            LandingGrade pendingGrade = _pendingDropLandingGrade;
            _pendingDropLandingZone = null;
            _pendingDropLandingGrade = LandingGrade.None;
            HandleLandingConfirmed(pendingGrade, pendingZone);
        }

        private void HandleCrateDropped(CargoCrate crate)
        {
            if (CurrentCheckpointIndex >= TotalCheckpoints) CurrentState = MissionState.ApproachLanding;
            UpdateStatusPrompt();
        }

        private void HandleVolatileExplosion(string reason)
        {
            if (CurrentState == MissionState.Failed || CurrentState == MissionState.Success) return;
            CurrentState = MissionState.Failed;
            PilotProgression.ResetStreak();
            _aircraft?.TriggerCrash();
            _cargoBay?.StopTimer();
            StatusMessage = $"{reason} Press [T] to Retry.";
        }

        private void HandleTouchdownEvaluated(LandingGrade grade, float vSpeed, float angle)
        {
            if (CurrentState == MissionState.Failed || CurrentState == MissionState.Success) return;
            if (grade == LandingGrade.Crash)
            {
                CurrentState = MissionState.Failed;
                PilotProgression.ResetStreak();
                _cargoBay?.StopTimer();
                string reason = _landingDetector != null && !string.IsNullOrEmpty(_landingDetector.LastCrashReason)
                    ? _landingDetector.LastCrashReason : $"V/S {vSpeed:F1} m/s, Tilt {angle:F0}°";
                StatusMessage = $"CRASHED: {reason}. Press [T] to Retry.";
                return;
            }

            if (CurrentCheckpointIndex < TotalCheckpoints)
                StatusMessage = $"Touchdown ({grade}), {TotalCheckpoints - CurrentCheckpointIndex} waypoint(s) left — take off!";
            else if (NeedsAirdropNow)
                StatusMessage = "Drop cargo over the orange smoke Camp [G] before completing delivery!";
            else
                StatusMessage = $"Touchdown: {grade}! Hold [SPACE / Trigger] to stop & unload cargo.";
        }

        private void HandleLandingConfirmed(LandingGrade grade, LandingZone zone)
        {
            if (CurrentState == MissionState.Failed || CurrentState == MissionState.Success) return;
            if (CurrentCheckpointIndex < TotalCheckpoints || NeedsAirdropNow)
            {
                // An early landing should not make all later landings impossible.
                _landingDetector?.ResetLandingState();
                return;
            }
            if (_cargoBay != null && _cargoBay.ActiveContract != null)
            {
                if (_cargoBay.ActiveContract.IsLakeRecon && !_cargoBay.IsLakeReconCompleted)
                {
                    StatusMessage = "SURVEY INCOMPLETE: Fly low over Timber Lake, then land again.";
                    _landingDetector?.ResetLandingState();
                    return;
                }
                if (_cargoBay.ActiveContract.RequiresAirdrop && !_cargoBay.IsAirdropLanded)
                {
                    StatusMessage = "DELIVERY PENDING: Wait for the parachute crate to land.";
                    _pendingDropLandingGrade = grade;
                    _pendingDropLandingZone = zone;
                    return;
                }
            }
            if (_destinationRunway != null && zone != _destinationRunway && !zone.isDestinationRunway)
            {
                StatusMessage = $"Landed at {zone.runwayName}. Deliver cargo to {_destinationRunway.runwayName}!";
                _landingDetector?.ResetLandingState();
                return;
            }

            CurrentState = MissionState.Success;
            _cargoBay?.StopTimer();
            _network?.SetArrivedAtAirstrip(zone); // Pilot is now parked at THIS airstrip for the next leg!

            CargoContract contract = _cargoBay != null ? _cargoBay.ActiveContract : null;
            float integrity = _cargoBay != null ? _cargoBay.IntegrityPercent : 100f;
            float elapsed = _cargoBay != null ? _cargoBay.ElapsedSeconds : 0f;
            bool dropHit = _cargoBay != null && _cargoBay.IsAirdropDropped;
            float dropDist = _cargoBay != null ? _cargoBay.AirdropDistanceMeters : 999f;
            FuelSystem fuel = _aircraft != null ? _aircraft.GetComponent<FuelSystem>() : null;
            float fuelPct = fuel != null ? fuel.FuelPercent : 100f;

            // DeliveryReceipt is a value type: calculate bonuses on a local variable,
            // then assign the fully populated result to the LastReceipt property.
            DeliveryReceipt receipt = DeliveryPayoutCalculator.Calculate(contract, grade, integrity, elapsed, dropHit, dropDist, fuelPct);
            FlightRandomEvents events = FindAnyObjectByType<FlightRandomEvents>();
            receipt.SpecialMissionBonus = events != null ? events.GetEarnedBonus(_cargoBay) : 0;
            int beforeStreak = receipt.TotalPayout + receipt.SpecialMissionBonus;
            PilotProgression.RecordDeliverySuccess();
            receipt.StreakMultiplier = PilotProgression.StreakMultiplier;
            receipt.StreakBonus = Mathf.RoundToInt(beforeStreak * (receipt.StreakMultiplier - 1f));
            receipt.TotalPayout = beforeStreak + receipt.StreakBonus;
            LastReceipt = receipt;
            EarnedReward = receipt.TotalPayout;
            PilotProgression.AddEarnings(EarnedReward);
            StatusMessage = $"ARRIVED AT {zone.runwayName.ToUpperInvariant()}! Paid ${EarnedReward} — Pick Next Leg!";
            OnDeliveryCompleted?.Invoke(LastReceipt);
        }

        private void UpdateStatusPrompt()
        {
            string rwy = _destinationRunway != null ? _destinationRunway.runwayName : "Destination";
            if (CurrentCheckpointIndex < TotalCheckpoints)
                StatusMessage = $"Waypoint {CurrentCheckpointIndex + 1}/{TotalCheckpoints} → {rwy}";
            else if (NeedsAirdropNow)
                StatusMessage = "Fly over Orange Smoke Camp & Press [G] to Drop Cargo!";
            else
                StatusMessage = $"Cleared to Land at [{rwy}] — Stop to Unload!";
        }
    }
}
