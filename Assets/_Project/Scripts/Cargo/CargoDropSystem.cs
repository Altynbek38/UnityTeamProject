using System;
using BushPilot.Flight;
using BushPilot.Missions;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BushPilot.Cargo
{
    /// <summary>
    /// Handles parachute cargo deployment on [G] / Joystick Button 4 via event subscription.
    /// Spawns a physical CargoCrate beneath the fuselage and updates CargoBay weight immediately.
    /// </summary>
    [RequireComponent(typeof(AircraftController))]
    [RequireComponent(typeof(CargoBay))]
    public class CargoDropSystem : MonoBehaviour
    {
        private AircraftController _aircraft;
        private CargoBay _cargoBay;
        private CargoDropZone _dropZone;
        private CargoCrate _activeCrate;
        private bool _isRuntimeGeneratedZone;

        public CargoDropZone ActiveDropZone => _dropZone;
        public string LastFeedbackMessage { get; private set; } = string.Empty;
        public float FeedbackTimer { get; private set; }

        public bool CanDropNow =>
            _aircraft != null && !_aircraft.IsGrounded && !_aircraft.IsCrashed
            && _cargoBay != null && _cargoBay.ActiveContract != null
            && _cargoBay.ActiveContract.RequiresAirdrop
            && _cargoBay.IsCargoOnBoard && !_cargoBay.IsAirdropDropped;

        public float DistanceToDropZone =>
            _dropZone != null ? Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_dropZone.transform.position.x, _dropZone.transform.position.z)) : float.MaxValue;

        public event Action<CargoCrate> OnCrateDropped;

        private void Awake()
        {
            _aircraft = GetComponent<AircraftController>();
            _cargoBay = GetComponent<CargoBay>();
        }

        private void OnEnable()
        {
            if (_aircraft != null && _aircraft.Input != null)
                _aircraft.Input.OnDropCargoTriggered += HandleDropRequested;
            if (_cargoBay != null)
                _cargoBay.OnAirdropScored += HandleAirdropScored;
        }

        private void OnDisable()
        {
            if (_aircraft != null && _aircraft.Input != null)
                _aircraft.Input.OnDropCargoTriggered -= HandleDropRequested;
            if (_cargoBay != null)
                _cargoBay.OnAirdropScored -= HandleAirdropScored;
        }

        private void Start()
        {
            MissionManager mission = FindAnyObjectByType<MissionManager>();
            _isRuntimeGeneratedZone = FindAnyObjectByType<CargoDropZone>() == null;
            _dropZone = CargoDropZone.EnsureDropZoneInScene(ComputeDefaultDropPosition(mission));
        }

        private void Update()
        {
            if (FeedbackTimer > 0f) FeedbackTimer -= Time.deltaTime;

            if (_aircraft != null && _aircraft.Input != null && _aircraft.Input.ResetPressed)
                ClearActiveCrate();

            // Hardware scancode fallback so [G] works reliably regardless of OS keyboard layout (EN/RU)
            if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
            {
                HandleDropRequested();
            }
        }

        private void HandleDropRequested()
        {
            if (_aircraft == null || _aircraft.IsCrashed || _cargoBay == null) return;

            if (_cargoBay.ActiveContract == null || !_cargoBay.ActiveContract.RequiresAirdrop)
            {
                ShowFeedback("Select [03. Camp Airdrop] on the runway to use Parachute Drop!", 3.2f);
                return;
            }
            if (_aircraft.IsGrounded)
            {
                ShowFeedback("Take off first before dropping the parachute crate!", 2.5f);
                return;
            }
            if (_cargoBay.IsAirdropDropped) return;

            DropCrate();
        }

        public void DropCrate()
        {
            if (!CanDropNow) return;
            if (_activeCrate != null) Destroy(_activeCrate.gameObject);

            GameObject crateObj = new GameObject("DroppedCargoCrate");
            crateObj.transform.position = transform.position - transform.up * 2.2f;
            crateObj.AddComponent<BoxCollider>().size = new Vector3(1.5f, 1.2f, 1.5f);
            crateObj.AddComponent<Rigidbody>();

            Collider[] planeColliders = _aircraft.GetComponentsInChildren<Collider>();
            _activeCrate = crateObj.AddComponent<CargoCrate>();
            _activeCrate.Launch(_aircraft.Rb.linearVelocity, planeColliders, _dropZone, _cargoBay);

            _cargoBay.ReleaseAirdropCargo();
            FlightCameraController cameraRig = FindAnyObjectByType<FlightCameraController>();
            cameraRig?.TriggerShake(0.18f, 0.20f);
            ShowFeedback("CARGO DROPPED! PARACHUTE DEPLOYED — TRACKING IMPACT...", 4.0f);
            OnCrateDropped?.Invoke(_activeCrate);
        }

        private void HandleAirdropScored(float distanceMeters, string gradeLabel)
        {
            ShowFeedback($"AIRDROP LANDED: {gradeLabel} ({distanceMeters:0}m from camp) — PROCEED TO RUNWAY!", 5.0f);
        }

        private void ShowFeedback(string msg, float duration)
        {
            LastFeedbackMessage = msg;
            FeedbackTimer = duration;
        }

        // Prevent an old parachute crate from scoring against the next contract.
        public void ClearActiveCrate()
        {
            if (_activeCrate != null) Destroy(_activeCrate.gameObject);
            _activeCrate = null;
            FeedbackTimer = 0f;
            LastFeedbackMessage = string.Empty;
        }

        // Relocate ONLY procedural camps; never move a scene-authored camp from the level designer.
        public void RefreshDropZoneForMission(MissionManager mission)
        {
            if (!_isRuntimeGeneratedZone || _dropZone == null) return;
            Vector3 pos = ComputeDefaultDropPosition(mission);
            if (Physics.Raycast(pos + Vector3.up * 250f, Vector3.down, out RaycastHit hit, 500f))
                pos.y = hit.point.y + 0.15f;
            else
                pos.y = 0.15f;
            _dropZone.transform.position = pos;
        }

        private Vector3 ComputeDefaultDropPosition(MissionManager mission)
        {
            if (mission != null && mission.DestinationRunway != null)
            {
                // Place camp right along the scenic descent leg between Checkpoint 3 and Final Approach
                Vector3 rwy = mission.DestinationRunway.transform.position;
                return new Vector3(rwy.x + 75f, 0f, rwy.z - 470f);
            }
            return transform.position + transform.forward * 500f + transform.right * 110f;
        }
    }
}
