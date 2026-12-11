using BushPilot.Cargo;
using BushPilot.Input;
using BushPilot.Missions;
using BushPilot.Progression;
using UnityEngine;

namespace BushPilot.Flight
{
    /// <summary>
    /// Core flight physics controller with responsive arcade-sim handling:
    /// aerodynamic velocity alignment, coordinated bank-to-turn, flaps, stall recovery, and ground steering.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(FlightInputAdapter))]
    public class AircraftController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private AircraftStats _stats;
        [SerializeField] private Transform _propellerTransform;
        [SerializeField] private Transform _visualModelRoot;

        [Header("Control Surfaces (Auto-detected if left empty)")]
        [SerializeField] private Transform _leftAileron;
        [SerializeField] private Transform _rightAileron;
        [SerializeField] private Transform _leftFlap;
        [SerializeField] private Transform _rightFlap;
        [SerializeField] private Transform _elevator;
        [SerializeField] private Transform _rightElevator;
        [SerializeField] private Transform _rudder;
        [SerializeField] private Transform _leftCockpitYoke;
        [SerializeField] private Transform _rightCockpitYoke;
        [SerializeField] private float _maxAileronDeflection = 16f;
        [SerializeField] private float _maxElevatorDeflection = 18f;
        [SerializeField] private float _maxRudderDeflection = 24f;

        [Header("Ground Check")]
        [SerializeField] private float _groundCheckDistance = 2.1f;
        [SerializeField] private LayerMask _groundLayers = ~0;

        private Rigidbody _rb;
        private FlightInputAdapter _input;
        private AircraftTelemetry _telemetry;
        private ControlSurfaceAnimator _surfaceAnimator;
        private FuelSystem _fuel;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;

        public float BaseMass => 12f;
        public bool IsControlsLocked { get; set; }
        public float ForwardSpeed => _telemetry != null ? _telemetry.ForwardSpeed : 0f;
        public float SpeedKmh => _telemetry != null ? _telemetry.SpeedKmh : 0f;
        public float VerticalSpeed => _telemetry != null ? _telemetry.VerticalSpeed : 0f;
        public float Altitude => _telemetry != null ? _telemetry.Altitude : transform.position.y;
        public float CurrentRollAngle => _telemetry != null ? _telemetry.CurrentRollAngle : 0f;
        public float CurrentPitchAngle => _telemetry != null ? _telemetry.CurrentPitchAngle : 0f;
        public float AngleOfAttack => _telemetry != null ? _telemetry.AngleOfAttack : 0f;
        public int FlapAngleDegrees => _input != null ? _input.FlapAngleDegrees : 0;
        public bool IsStalling => _telemetry != null && _telemetry.IsStalling;
        public bool IsGrounded => _telemetry != null && _telemetry.IsGrounded;
        public bool IsCrashed { get; private set; }

        public AircraftStats Stats => _stats;
        public FlightInputAdapter Input => _input;
        public Rigidbody Rb => _rb;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _input = GetComponent<FlightInputAdapter>();
            _telemetry = GetComponent<AircraftTelemetry>() ?? gameObject.AddComponent<AircraftTelemetry>();
            _surfaceAnimator = GetComponent<ControlSurfaceAnimator>() ?? gameObject.AddComponent<ControlSurfaceAnimator>();

            if (GetComponent<CargoBay>() == null) gameObject.AddComponent<CargoBay>();
            if (GetComponent<CargoDropSystem>() == null) gameObject.AddComponent<CargoDropSystem>();
            if (GetComponent<WindController>() == null) gameObject.AddComponent<WindController>();
            _fuel = GetComponent<FuelSystem>() ?? gameObject.AddComponent<FuelSystem>();
            if (GetComponent<BushPilot.Audio.EngineAudioController>() == null)
                gameObject.AddComponent<BushPilot.Audio.EngineAudioController>();

            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            ConfigureRigidbody();
        }

        private void Start()
        {
            ControlSurfaceRig initialRig = new ControlSurfaceRig
            {
                Propeller = _propellerTransform,
                LeftAileron = _leftAileron, RightAileron = _rightAileron,
                LeftFlap = _leftFlap, RightFlap = _rightFlap,
                LeftElevator = _elevator, RightElevator = _rightElevator,
                Rudder = _rudder, LeftYoke = _leftCockpitYoke, RightYoke = _rightCockpitYoke
            };

            ControlSurfaceRig readyRig = CessnaRigSetup.BuildRig(transform, _visualModelRoot, initialRig);
            _surfaceAnimator.Initialize(readyRig, _maxAileronDeflection, _maxElevatorDeflection, _maxRudderDeflection);

            FlightVisualEffects vfx = GetComponent<FlightVisualEffects>() ?? gameObject.AddComponent<FlightVisualEffects>();
            vfx.Initialize(this, GetComponent<LandingDetector>(), FindFirstObjectByType<MissionManager>());
        }

        private void ConfigureRigidbody()
        {
            _rb.mass = BaseMass;
            _rb.linearDamping = 0.18f;
            _rb.angularDamping = 3.2f; // Crisp damping eliminates sloppy wobble
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            if (_stats != null) _rb.maxAngularVelocity = _stats.maxAngularVelocity;
        }

        private void Update()
        {
            if (!IsControlsLocked && _input != null && _input.ResetPressed) ResetAircraft();
            _surfaceAnimator.Animate(IsControlsLocked ? null : _input, IsCrashed);
        }

        private void FixedUpdate()
        {
            if (_stats == null || IsCrashed) return;

            int flapStage = _input != null ? _input.FlapIndex : 0;
            _telemetry.Sample(_rb, _stats, flapStage, _groundCheckDistance, _groundLayers);

            if (IsControlsLocked)
            {
                _rb.linearVelocity = Vector3.Lerp(_rb.linearVelocity, Vector3.zero, 5f * Time.fixedDeltaTime);
                return;
            }

            ApplyThrustAndDrag(flapStage);
            ApplyAerodynamicLift(flapStage);
            AlignVelocityToNose();
            ApplySteeringTorque();
        }

        private void ApplyThrustAndDrag(int flapStage)
        {
            float effectiveMaxSpeed = Mathf.Max(22f, _stats.maxSpeed * (1f - flapStage * 0.14f));
            bool hasFuel = _fuel == null || _fuel.HasFuel;
            float throttle = hasFuel && _input != null ? _input.Throttle : 0f;

            if (ForwardSpeed < effectiveMaxSpeed && throttle > 0.001f)
            {
                float speedRatio = Mathf.Clamp01(ForwardSpeed / effectiveMaxSpeed);
                float thrustFactor = Mathf.Lerp(1.15f, 0.25f, speedRatio * speedRatio);
                float maxThrust = _stats.maxThrust * PilotProgression.ThrustMultiplier;
                _rb.AddForce(transform.forward * (throttle * maxThrust * thrustFactor), ForceMode.Force);
            }

            Vector3 localVel = transform.InverseTransformDirection(_rb.linearVelocity);
            localVel.x = Mathf.Lerp(localVel.x, 0f, _stats.sideDrag * 1.6f * Time.fixedDeltaTime);

            if (flapStage > 0 && localVel.z > 5f)
                localVel.z = Mathf.MoveTowards(localVel.z, 0f, flapStage * _stats.flapDragPerStage * localVel.z * Time.fixedDeltaTime);

            if (IsGrounded && _input != null && _input.IsBraking)
                localVel.z = Mathf.MoveTowards(localVel.z, 0f, _stats.groundBrakeDrag * 8.5f * Time.fixedDeltaTime);

            _rb.linearVelocity = transform.TransformDirection(localVel);
        }

        private void ApplyAerodynamicLift(int flapStage)
        {
            float effectiveTakeoff = Mathf.Max(8f, _stats.takeoffSpeed - flapStage * 1.6f);
            float liftFactor = Mathf.InverseLerp(3f, effectiveTakeoff, ForwardSpeed);
            if (liftFactor <= 0.01f) return;

            float baseGravity = Physics.gravity.magnitude * BaseMass;
            // Maintain gentle lift even during 35-45 deg banked turns so turns feel smooth instead of sinking
            float upright = Mathf.Lerp(0.72f, 1.0f, Mathf.Clamp01(Vector3.Dot(transform.up, Vector3.up)));
            float flapBonus = flapStage * _stats.flapLiftBonusPerStage;
            float stallPenalty = IsStalling ? 0.48f : 1.0f;

            float liftForce = baseGravity * liftFactor * (0.96f + 0.28f * (_stats.liftPower + flapBonus)) * upright * stallPenalty;
            _rb.AddForce(transform.up * liftForce, ForceMode.Force);
        }

        private void AlignVelocityToNose()
        {
            if (IsGrounded || IsStalling || ForwardSpeed < 8f) return;
            // Redirect velocity smoothly toward where the nose points so the plane carves clean turns
            float speed = _rb.linearVelocity.magnitude;
            Vector3 aligned = Vector3.Slerp(_rb.linearVelocity.normalized, transform.forward, 4.2f * Time.fixedDeltaTime);
            _rb.linearVelocity = aligned * speed;
        }

        private void ApplySteeringTorque()
        {
            if (_input == null) return;

            float airflow = Mathf.Lerp(0.30f, 1f, Mathf.InverseLerp(2f, _stats.takeoffSpeed, ForwardSpeed));
            float pitchTorque = _input.Pitch * _stats.pitchTorque * 1.15f * airflow + (IsStalling ? _stats.stallNoseDropTorque : 0f);
            float rollTorque = -_input.Roll * _stats.rollTorque * 1.25f * airflow;
            float yawInput = IsGrounded ? Mathf.Clamp(_input.Yaw + _input.Roll * 0.7f, -1f, 1f) : _input.Yaw;
            float yawTorque = yawInput * _stats.yawTorque * (IsGrounded ? 1.25f : 1.0f);

            // Coordinated bank-to-turn: banking automatically carves a smooth turn in the bank direction
            if (!IsGrounded)
                yawTorque += -Mathf.Sin(CurrentRollAngle * Mathf.Deg2Rad) * (_stats.yawTorque * 1.35f) * airflow;

            _rb.AddRelativeTorque(new Vector3(pitchTorque, yawTorque, rollTorque), ForceMode.Force);

            // Smooth auto-level stabilization when pilot releases controls
            if (!IsGrounded && Mathf.Abs(_input.Roll) < 0.05f)
                _rb.AddRelativeTorque(new Vector3(0f, 0f, -CurrentRollAngle * 0.85f * _stats.autoStabilization), ForceMode.Force);

            if (!IsGrounded && !IsStalling && Mathf.Abs(_input.Pitch) < 0.05f)
                _rb.AddRelativeTorque(new Vector3(-CurrentPitchAngle * 0.45f * _stats.autoStabilization, 0f, 0f), ForceMode.Force);
        }

        public void TriggerCrash()
        {
            if (IsCrashed) return;
            IsCrashed = true;
            _telemetry?.ClearStall();
            _input?.SetThrottleImmediate(0f);
        }

        public void SetSpawnPoint(Vector3 position, Quaternion rotation)
        {
            _spawnPosition = position;
            _spawnRotation = rotation;
            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
        }

        public void ResetAircraft()
        {
            IsCrashed = false;
            _telemetry?.ClearStall();
            if (_input != null) { _input.SetThrottleImmediate(0f); _input.ResetFlaps(); }

            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);

            GetComponent<LandingDetector>()?.ResetLandingState();
            GetComponent<CargoBay>()?.ResetCargo();
            _fuel?.Refill();
        }
    }
}
