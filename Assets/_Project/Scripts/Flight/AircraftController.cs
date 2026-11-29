using BushPilot.Input;
using UnityEngine;

namespace BushPilot.Flight
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(FlightInputAdapter))]
    public class AircraftController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private AircraftStats _stats;
        [SerializeField] private Transform _propellerTransform;
        [SerializeField] private Transform _visualModelRoot;

        [Header("Animated Control Surfaces")]
        [Tooltip("Outer wing control surfaces (bank left/right).")]
        [SerializeField] private Transform _leftAileron;
        [SerializeField] private Transform _rightAileron;
        [Tooltip("Inner wing control surfaces closest to fuselage (drop down on Flaps V key: 0° / 15° / 30°).")]
        [SerializeField] private Transform _leftFlap;
        [SerializeField] private Transform _rightFlap;
        [Tooltip("Horizontal tail control surfaces (pitch up/down). Supports split left/right elevators.")]
        [SerializeField] private Transform _elevator;
        [SerializeField] private Transform _rightElevator;
        [Tooltip("Vertical tail fin control surface (yaw left/right).")]
        [SerializeField] private Transform _rudder;
        [Tooltip("Optional interior cockpit yokes/steering wheels that rotate with Roll and pull with Pitch.")]
        [SerializeField] private Transform _leftCockpitYoke;
        [SerializeField] private Transform _rightCockpitYoke;
        [SerializeField] private float _maxAileronDeflection = 16f;
        [SerializeField] private float _maxElevatorDeflection = 18f;
        [SerializeField] private float _maxRudderDeflection = 24f;

        private Quaternion _leftAileronBaseRot;
        private Quaternion _rightAileronBaseRot;
        private Quaternion _leftFlapBaseRot;
        private Quaternion _rightFlapBaseRot;
        private Quaternion _elevatorBaseRot;
        private Quaternion _rightElevatorBaseRot;
        private Quaternion _rudderBaseRot;
        private Quaternion _leftYokeBaseRot;
        private Quaternion _rightYokeBaseRot;
        private Vector3 _leftYokeBasePos;
        private Vector3 _rightYokeBasePos;
        private bool _controlSurfacesInitialized;

        [Header("Ground Check")]
        [SerializeField] private float _groundCheckDistance = 2.1f;
        [SerializeField] private LayerMask _groundLayers = ~0;

        private Rigidbody _rb;
        private FlightInputAdapter _input;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;

        // Telemetry for HUD & LandingDetector
        public float ForwardSpeed { get; private set; }
        public float SpeedKmh => ForwardSpeed * 3.6f;
        public float VerticalSpeed { get; private set; }
        public float Altitude { get; private set; }
        public float CurrentRollAngle { get; private set; }
        public float CurrentPitchAngle { get; private set; }
        public float AngleOfAttack { get; private set; }
        public int FlapAngleDegrees => _input != null ? _input.FlapAngleDegrees : 0;
        public bool IsStalling { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool IsCrashed { get; private set; }

        public AircraftStats Stats => _stats;
        public FlightInputAdapter Input => _input;
        public Rigidbody Rb => _rb;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _input = GetComponent<FlightInputAdapter>();

            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;

            ConfigureRigidbody();
        }

        private void Start()
        {
            DisableImportedAnimators();
            WrapAndCacheControlSurfaces();
            InitializeVisualEffects();
        }

        private void InitializeVisualEffects()
        {
            FlightVisualEffects vfx = GetComponent<FlightVisualEffects>();
            if (vfx == null)
            {
                vfx = gameObject.AddComponent<FlightVisualEffects>();
            }
            LandingDetector detector = GetComponent<LandingDetector>();
            BushPilot.Missions.MissionManager missionMgr = FindFirstObjectByType<BushPilot.Missions.MissionManager>();
            vfx.Initialize(this, detector, missionMgr);
        }

        private void DisableImportedAnimators()
        {
            foreach (Animator anim in GetComponentsInChildren<Animator>(true))
            {
                anim.enabled = false;
            }
            foreach (Animation legacyAnim in GetComponentsInChildren<Animation>(true))
            {
                legacyAnim.enabled = false;
            }
        }

        private void WrapAndCacheControlSurfaces()
        {
            if (_controlSurfacesInitialized) return;
            _controlSurfacesInitialized = true;

            AutoDetectFlapsAndTailIfUnassigned();

            _propellerTransform = EnsureCenteredPivot(_propellerTransform, "Propeller_AutoPivot", false, false);
            _leftAileron = EnsureCenteredPivot(_leftAileron, "LeftAileron_AutoPivot", true, false);
            _rightAileron = EnsureCenteredPivot(_rightAileron, "RightAileron_AutoPivot", true, false);
            _leftFlap = EnsureCenteredPivot(_leftFlap, "LeftFlap_AutoPivot", true, false);
            _rightFlap = EnsureCenteredPivot(_rightFlap, "RightFlap_AutoPivot", true, false);
            _elevator = EnsureCenteredPivot(_elevator, "Elevator_AutoPivot", true, false);
            _rightElevator = EnsureCenteredPivot(_rightElevator, "RightElevator_AutoPivot", true, false);
            _rudder = EnsureCenteredPivot(_rudder, "Rudder_AutoPivot", true, true);
            _leftCockpitYoke = EnsureCenteredPivot(_leftCockpitYoke, "LeftYoke_AutoPivot", false, false);
            _rightCockpitYoke = EnsureCenteredPivot(_rightCockpitYoke, "RightYoke_AutoPivot", false, false);

            if (_leftAileron != null) _leftAileronBaseRot = _leftAileron.localRotation;
            if (_rightAileron != null) _rightAileronBaseRot = _rightAileron.localRotation;
            if (_leftFlap != null) _leftFlapBaseRot = _leftFlap.localRotation;
            if (_rightFlap != null) _rightFlapBaseRot = _rightFlap.localRotation;
            if (_elevator != null) _elevatorBaseRot = _elevator.localRotation;
            if (_rightElevator != null) _rightElevatorBaseRot = _rightElevator.localRotation;
            if (_rudder != null) _rudderBaseRot = _rudder.localRotation;
            if (_leftCockpitYoke != null)
            {
                _leftYokeBaseRot = _leftCockpitYoke.localRotation;
                _leftYokeBasePos = _leftCockpitYoke.localPosition;
            }
            if (_rightCockpitYoke != null)
            {
                _rightYokeBaseRot = _rightCockpitYoke.localRotation;
                _rightYokeBasePos = _rightCockpitYoke.localPosition;
            }
        }

        /// <summary>
        /// Automatically finds the inner wing flaps, tail elevators (left & right), tail rudder, and interior cockpit steering yokes
        /// if the user has not manually assigned them in the Inspector yet.
        /// </summary>
        private void AutoDetectFlapsAndTailIfUnassigned()
        {
            if (_visualModelRoot == null) return;

            Renderer[] renderers = _visualModelRoot.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            // Use outer ailerons as reference if assigned
            float leftAileronX = -3.8f;
            float rightAileronX = 3.8f;
            float wingY = 0.5f;
            float wingZ = 0f;

            if (_leftAileron != null && _leftAileron.GetComponentInChildren<Renderer>() is Renderer lar)
            {
                Vector3 localLA = transform.InverseTransformPoint(lar.bounds.center);
                leftAileronX = localLA.x;
                wingY = localLA.y;
                wingZ = localLA.z;
            }
            if (_rightAileron != null && _rightAileron.GetComponentInChildren<Renderer>() is Renderer rar)
            {
                Vector3 localRA = transform.InverseTransformPoint(rar.bounds.center);
                rightAileronX = localRA.x;
            }

            Transform bestLeftFlap = null;
            float bestLeftScore = float.MaxValue;
            Transform bestRightFlap = null;
            float bestRightScore = float.MaxValue;

            Transform bestRudder = null;
            float bestRudderZ = float.MaxValue;

            Transform bestLeftElevator = null;
            float bestLeftElevZ = float.MaxValue;
            Transform bestRightElevator = null;
            float bestRightElevZ = float.MaxValue;

            foreach (Renderer r in renderers)
            {
                if (r.transform == _leftAileron || r.transform == _rightAileron || r.transform == _propellerTransform)
                {
                    continue;
                }

                string objName = r.gameObject.name;

                // 0. Check for interior cockpit steering yokes (Cessna_Interior_Steering_MAT_0)
                if (objName.IndexOf("Steering", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (_leftCockpitYoke == null) _leftCockpitYoke = r.transform;
                    else if (_rightCockpitYoke == null && r.transform != _leftCockpitYoke) _rightCockpitYoke = r.transform;
                    continue;
                }

                if (objName.IndexOf("Interior", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    objName.IndexOf("Glass", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                Bounds b = r.bounds;
                float maxDim = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (maxDim > 3.5f || maxDim < 0.35f)
                {
                    // Skip full fuselage/main wing and tiny bolts
                    continue;
                }

                Vector3 localCenter = transform.InverseTransformPoint(b.center);

                // 1. Inner Wing Flaps (near wing height & trailing edge, between fuselage and outer ailerons)
                if (b.size.y < 0.75f && Mathf.Abs(localCenter.y - wingY) < 0.7f && Mathf.Abs(localCenter.z - wingZ) < 1.2f)
                {
                    if (localCenter.x < -0.6f && localCenter.x > leftAileronX + 0.5f)
                    {
                        float dist = Mathf.Abs(localCenter.z - wingZ) + Mathf.Abs(localCenter.y - wingY);
                        if (dist < bestLeftScore)
                        {
                            bestLeftScore = dist;
                            bestLeftFlap = r.transform;
                        }
                    }
                    else if (localCenter.x > 0.6f && localCenter.x < rightAileronX - 0.5f)
                    {
                        float dist = Mathf.Abs(localCenter.z - wingZ) + Mathf.Abs(localCenter.y - wingY);
                        if (dist < bestRightScore)
                        {
                            bestRightScore = dist;
                            bestRightFlap = r.transform;
                        }
                    }
                }

                // 2. Tail Control Surfaces (located at the rear of the aircraft: localCenter.z < -2.2m)
                if (localCenter.z < -2.2f)
                {
                    // Vertical Rudder: tall in Y (> 0.65m), narrow in X (< 0.65m), centered near X = 0
                    // Important: Cessna vertical tail is split into front fin and rear rudder — pick the REARMOST part (minimum localCenter.z)!
                    if (b.size.y > b.size.x * 1.35f && Mathf.Abs(localCenter.x) < 0.65f)
                    {
                        if (localCenter.z < bestRudderZ)
                        {
                            bestRudderZ = localCenter.z;
                            bestRudder = r.transform;
                        }
                    }
                    // Horizontal Elevator(s): wide in X (> b.size.y * 1.4f), flat in Y (< 0.65m)
                    // Important: Horizontal stabilizer is also split into front fixed stabilizer and rear movable elevator — pick the REARMOST part!
                    else if (b.size.x > b.size.y * 1.4f && b.size.y < 0.65f && b.size.z < 0.85f)
                    {
                        if (Mathf.Abs(localCenter.x) < 0.35f)
                        {
                            if (localCenter.z < bestLeftElevZ)
                            {
                                bestLeftElevZ = localCenter.z;
                                bestLeftElevator = r.transform;
                            }
                        }
                        else if (localCenter.x < -0.2f)
                        {
                            if (localCenter.z < bestLeftElevZ)
                            {
                                bestLeftElevZ = localCenter.z;
                                bestLeftElevator = r.transform;
                            }
                        }
                        else if (localCenter.x > 0.2f)
                        {
                            if (localCenter.z < bestRightElevZ)
                            {
                                bestRightElevZ = localCenter.z;
                                bestRightElevator = r.transform;
                            }
                        }
                    }
                }
            }

            if (_leftFlap == null && bestLeftFlap != null) _leftFlap = bestLeftFlap;
            if (_rightFlap == null && bestRightFlap != null) _rightFlap = bestRightFlap;

            // Cessna172.fbx mesh Cessna_Exterior_Body_MAT_0.017 (right flap) has self-intersecting n-gons
            // that Unity's FBX importer discards, leaving the right flap invisible even though its Renderer exists.
            // Detect missing or broken right flap (fewer triangles than left flap) and replace it with a true mirrored clone!
            if (_leftFlap != null && IsRightFlapMissingOrBroken(_leftFlap, _rightFlap))
            {
                if (_rightFlap != null && _rightFlap != _leftFlap)
                {
                    foreach (Renderer brokenR in _rightFlap.GetComponentsInChildren<Renderer>(true))
                    {
                        brokenR.enabled = false;
                    }
                }
                _rightFlap = CreateMirroredFlapFromLeft(_leftFlap);
            }

            if (_rudder == null && bestRudder != null) _rudder = bestRudder;
            if (_elevator == null && bestLeftElevator != null) _elevator = bestLeftElevator;
            if (_rightElevator == null && bestRightElevator != null && bestRightElevator != _elevator) _rightElevator = bestRightElevator;
        }

        private bool IsRightFlapMissingOrBroken(Transform leftFlap, Transform rightFlap)
        {
            if (rightFlap == null || rightFlap == leftFlap) return true;
            if (rightFlap.name.IndexOf("0.017", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;

            MeshFilter leftMf = leftFlap.GetComponentInChildren<MeshFilter>();
            MeshFilter rightMf = rightFlap.GetComponentInChildren<MeshFilter>();
            if (rightMf == null || rightMf.sharedMesh == null || rightMf.sharedMesh.vertexCount < 8) return true;
            if (leftMf != null && leftMf.sharedMesh != null)
            {
                // If Unity discarded polygons during FBX import, triangle count drops dramatically vs the intact left flap
                if (rightMf.sharedMesh.vertexCount < leftMf.sharedMesh.vertexCount * 0.75f)
                {
                    return true;
                }
            }
            return false;
        }

        private Transform CreateMirroredFlapFromLeft(Transform leftFlap)
        {
            if (leftFlap == null) return null;
            Renderer leftRenderer = leftFlap.GetComponentInChildren<Renderer>();
            if (leftRenderer == null) return null;

            GameObject mirrored = Instantiate(leftFlap.gameObject, leftFlap.parent, false);
            mirrored.name = "RightFlap_Mirrored";

            // Mirror across aircraft X = 0 plane so the trapezoid airfoil shape matches the right wing cutout exactly!
            Vector3 lp = leftFlap.localPosition;
            mirrored.transform.localPosition = new Vector3(-lp.x, lp.y, lp.z);
            mirrored.transform.localRotation = leftFlap.localRotation;
            Vector3 ls = leftFlap.localScale;
            mirrored.transform.localScale = new Vector3(-Mathf.Abs(ls.x), ls.y, ls.z);

            Renderer mirroredRenderer = mirrored.GetComponentInChildren<Renderer>();
            if (mirroredRenderer == null)
            {
                Destroy(mirrored);
                return null;
            }
            mirroredRenderer.enabled = true;

            // Fine-align world position to the exact mirror of left flap's world bounds center
            Vector3 localCenter = transform.InverseTransformPoint(leftRenderer.bounds.center);
            Vector3 mirroredWorldCenter = transform.TransformPoint(new Vector3(-localCenter.x, localCenter.y, localCenter.z));
            Vector3 shift = mirroredWorldCenter - mirroredRenderer.bounds.center;
            if (shift.sqrMagnitude > 0.0001f)
            {
                mirrored.transform.position += shift;
            }

            return mirrored.transform;
        }

        private Transform EnsureCenteredPivot(Transform part, string pivotName, bool hingeAtLeadingEdge, bool isRudder)
        {
            if (part == null) return null;

            Renderer r = part.GetComponentInChildren<Renderer>();
            if (r == null) return part;

            Bounds b = r.bounds;
            GameObject pivot = new GameObject(pivotName);
            pivot.transform.SetParent(part.parent, true);

            // Place hinge at the front leading edge (+Z) of wing flaps/ailerons/elevators, and swept leading edge for rudder
            Vector3 hingeWorldPos = b.center;
            if (hingeAtLeadingEdge)
            {
                float forwardFactor = isRudder ? 0.45f : 0.68f;
                hingeWorldPos += transform.forward * (b.extents.z * forwardFactor);
            }

            pivot.transform.position = hingeWorldPos;
            // Cessna 172 vertical fin / rudder leading edge sweeps BACKWARD by 21.6° (-21.6° around X tilts +Y toward -Z).
            // Aligning the rudder pivot to this exact hinge line keeps the entire leading edge flush against the vertical fin!
            pivot.transform.rotation = isRudder
                ? transform.rotation * Quaternion.Euler(-21.6f, 0f, 0f)
                : transform.rotation;

            part.SetParent(pivot.transform, true);
            return pivot.transform;
        }

        private void ConfigureRigidbody()
        {
            _rb.mass = 12f;
            _rb.linearDamping = 0.25f;
            _rb.angularDamping = 2.2f;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            if (_stats != null)
            {
                _rb.maxAngularVelocity = _stats.maxAngularVelocity;
            }
        }

        private void Update()
        {
            if (_input != null && _input.ResetPressed)
            {
                ResetAircraft();
            }

            AnimatePropeller();
            AnimateControlSurfaces();
        }

        private void FixedUpdate()
        {
            if (_stats == null || IsCrashed)
            {
                return;
            }

            UpdateTelemetry();
            ApplyThrustAndDrag();
            ApplyAerodynamicLift();
            ApplySteeringTorque();
        }

        private void UpdateTelemetry()
        {
            Vector3 velocity = _rb.linearVelocity;
            ForwardSpeed = Mathf.Max(0f, Vector3.Dot(velocity, transform.forward));
            VerticalSpeed = velocity.y;
            Altitude = transform.position.y;

            // Signed roll & pitch angles (-180..180)
            Vector3 euler = transform.eulerAngles;
            CurrentPitchAngle = NormalizeAngle(euler.x);
            CurrentRollAngle = NormalizeAngle(euler.z);

            // Angle of Attack (deg between aircraft forward and velocity vector)
            if (velocity.sqrMagnitude > 1.5f)
            {
                Vector3 localVel = transform.InverseTransformDirection(velocity.normalized);
                AngleOfAttack = -Mathf.Atan2(localVel.y, Mathf.Max(0.01f, localVel.z)) * Mathf.Rad2Deg;
            }
            else
            {
                AngleOfAttack = 0f;
            }

            // Raycast ground check ignoring self colliders
            IsGrounded = Physics.Raycast(
                transform.position + Vector3.up * 0.4f,
                Vector3.down,
                out RaycastHit hit,
                _groundCheckDistance + 0.4f,
                _groundLayers,
                QueryTriggerInteraction.Ignore) && hit.rigidbody != _rb;

            // Aerodynamic Stall detection when airborne
            int flapStage = _input != null ? _input.FlapIndex : 0;
            float effectiveStallSpeed = _stats.stallSpeed - flapStage * 1.4f;
            bool noseTooHigh = -CurrentPitchAngle > _stats.criticalStallPitchAngle || AngleOfAttack > _stats.criticalStallPitchAngle;
            IsStalling = !IsGrounded && Altitude > 4f && (ForwardSpeed < effectiveStallSpeed || (ForwardSpeed < _stats.takeoffSpeed * 1.15f && noseTooHigh));
        }

        private void ApplyThrustAndDrag()
        {
            int flapStage = _input != null ? _input.FlapIndex : 0;

            // Flaps slightly reduce effective top speed and add aerodynamic drag for steeper approaches
            float effectiveMaxSpeed = Mathf.Max(20f, _stats.maxSpeed * (1f - flapStage * 0.14f));

            // 1. Forward Engine Thrust
            float throttle = _input != null ? _input.Throttle : 0f;
            if (ForwardSpeed < effectiveMaxSpeed)
            {
                float speedRatio = Mathf.Clamp01(ForwardSpeed / effectiveMaxSpeed);
                float thrustFactor = Mathf.Lerp(1f, 0.2f, speedRatio * speedRatio);
                _rb.AddForce(transform.forward * (throttle * _stats.maxThrust * thrustFactor), ForceMode.Force);
            }

            // 2. Sideways Velocity Damping & Flap Parasitic Drag
            Vector3 localVel = transform.InverseTransformDirection(_rb.linearVelocity);
            localVel.x = Mathf.Lerp(localVel.x, 0f, _stats.sideDrag * Time.fixedDeltaTime);

            if (flapStage > 0 && localVel.z > 5f)
            {
                float flapDrag = flapStage * _stats.flapDragPerStage;
                localVel.z = Mathf.MoveTowards(localVel.z, 0f, flapDrag * localVel.z * Time.fixedDeltaTime);
            }

            // 3. Wheel Brakes on Ground
            if (IsGrounded && _input != null && _input.IsBraking)
            {
                localVel.z = Mathf.MoveTowards(localVel.z, 0f, _stats.groundBrakeDrag * 8f * Time.fixedDeltaTime);
            }

            _rb.linearVelocity = transform.TransformDirection(localVel);
        }

        private void ApplyAerodynamicLift()
        {
            int flapStage = _input != null ? _input.FlapIndex : 0;

            // Flaps lower the minimum speed needed for full lift
            float effectiveTakeoffSpeed = Mathf.Max(8f, _stats.takeoffSpeed - flapStage * 1.6f);
            float liftFactor = Mathf.InverseLerp(3f, effectiveTakeoffSpeed, ForwardSpeed);
            if (liftFactor <= 0.01f)
            {
                return;
            }

            float uprightFactor = Mathf.Clamp01(Vector3.Dot(transform.up, Vector3.up));
            float gravityCompensation = Physics.gravity.magnitude * _rb.mass;

            float flapBonus = flapStage * _stats.flapLiftBonusPerStage;
            float stallPenalty = IsStalling ? 0.52f : 1.0f;

            float liftForce = gravityCompensation * liftFactor * (0.88f + 0.28f * (_stats.liftPower + flapBonus)) * uprightFactor * stallPenalty;
            _rb.AddForce(transform.up * liftForce, ForceMode.Force);
        }

        private void ApplySteeringTorque()
        {
            if (_input == null)
            {
                return;
            }

            float airflowAuthority = Mathf.Lerp(0.25f, 1f, Mathf.InverseLerp(2f, _stats.takeoffSpeed, ForwardSpeed));

            // Pitch: positive _input.Pitch (W / Stick Forward) pushes nose DOWN (+X rotation in Unity)
            // Negative _input.Pitch (S / Pull Stick Back) pulls nose UP (-X rotation in Unity)
            float pitchTorque = _input.Pitch * _stats.pitchTorque * airflowAuthority;

            // Natural stall recovery: if stalling, gently drop the nose to regain airspeed
            if (IsStalling)
            {
                pitchTorque += _stats.stallNoseDropTorque;
            }

            // Roll: positive _input.Roll banks RIGHT (negative Z rotation in Unity)
            float rollTorque = -_input.Roll * _stats.rollTorque * airflowAuthority;

            // Yaw: positive _input.Yaw turns nose RIGHT (positive Y rotation)
            float yawTorque = _input.Yaw * _stats.yawTorque;

            // Coordinated turn: banking slightly yaws the aircraft naturally in the direction of the bank
            if (!IsGrounded)
            {
                float bankYaw = -Mathf.Sin(CurrentRollAngle * Mathf.Deg2Rad) * (_stats.yawTorque * 0.45f) * airflowAuthority;
                yawTorque += bankYaw;
            }

            _rb.AddRelativeTorque(new Vector3(pitchTorque, yawTorque, rollTorque), ForceMode.Force);

            // Gentle auto-leveling on roll when pilot releases Roll stick
            if (Mathf.Abs(_input.Roll) < 0.05f)
            {
                float rollCorrection = -CurrentRollAngle * 0.45f * _stats.autoStabilization;
                _rb.AddRelativeTorque(new Vector3(0f, 0f, rollCorrection), ForceMode.Force);
            }
        }

        private void AnimatePropeller()
        {
            if (_propellerTransform == null || IsCrashed)
            {
                return;
            }

            float throttle = _input != null ? _input.Throttle : 0f;
            float rpmSpeed = Mathf.Lerp(450f, 2600f, throttle);
            _propellerTransform.Rotate(Vector3.forward, rpmSpeed * Time.deltaTime, Space.Self);
        }

        private void AnimateControlSurfaces()
        {
            if (_input == null || IsCrashed)
            {
                return;
            }

            float dt = 12f * Time.deltaTime;
            float flapTargetAngle = _input.FlapAngleDegrees; // 0°, 15°, or 30°

            // 1. Outer Left & Right Ailerons: purely bank left/right on Roll (never affected by Flaps!)
            if (_leftAileron != null)
            {
                Quaternion target = _leftAileronBaseRot * Quaternion.Euler(_input.Roll * _maxAileronDeflection, 0f, 0f);
                _leftAileron.localRotation = Quaternion.Slerp(_leftAileron.localRotation, target, dt);
            }
            if (_rightAileron != null)
            {
                Quaternion target = _rightAileronBaseRot * Quaternion.Euler(-_input.Roll * _maxAileronDeflection, 0f, 0f);
                _rightAileron.localRotation = Quaternion.Slerp(_rightAileron.localRotation, target, dt);
            }

            // 2. Inner Left & Right Flaps: symmetrically drop DOWNWARD to 0° / -15° / -30° when Flaps [V] are deployed!
            if (_leftFlap != null)
            {
                Quaternion target = _leftFlapBaseRot * Quaternion.Euler(-flapTargetAngle, 0f, 0f);
                _leftFlap.localRotation = Quaternion.Slerp(_leftFlap.localRotation, target, 6f * Time.deltaTime);
            }
            if (_rightFlap != null)
            {
                Quaternion target = _rightFlapBaseRot * Quaternion.Euler(-flapTargetAngle, 0f, 0f);
                _rightFlap.localRotation = Quaternion.Slerp(_rightFlap.localRotation, target, 6f * Time.deltaTime);
            }

            // 3. Elevators on horizontal tail:
            // When pilot pulls stick back (S / Pitch < 0), elevator trailing edge must deflect UP (+X rotation in Unity)!
            // When pilot pushes stick forward (W / Pitch > 0), elevator trailing edge deflects DOWN (-X rotation)!
            if (_elevator != null)
            {
                Quaternion target = _elevatorBaseRot * Quaternion.Euler(-_input.Pitch * _maxElevatorDeflection, 0f, 0f);
                _elevator.localRotation = Quaternion.Slerp(_elevator.localRotation, target, dt);
            }
            if (_rightElevator != null)
            {
                Quaternion target = _rightElevatorBaseRot * Quaternion.Euler(-_input.Pitch * _maxElevatorDeflection, 0f, 0f);
                _rightElevator.localRotation = Quaternion.Slerp(_rightElevator.localRotation, target, dt);
            }

            // 4. Rudder on vertical tail fin (deflects around swept leading-edge hinge on Yaw)
            if (_rudder != null)
            {
                Quaternion target = _rudderBaseRot * Quaternion.Euler(0f, -_input.Yaw * _maxRudderDeflection, 0f);
                _rudder.localRotation = Quaternion.Slerp(_rudder.localRotation, target, dt);
            }

            // 5. Interior Cockpit Yokes:
            // Important: Cessna172_Model has scale 109.9, so move in world/root space by just 4cm (0.04m) rather than 6.5m!
            Vector3 worldPitchSlide = -transform.forward * (_input.Pitch * 0.04f);
            if (_leftCockpitYoke != null)
            {
                Quaternion targetRot = _leftYokeBaseRot * Quaternion.Euler(0f, 0f, -_input.Roll * 45f);
                _leftCockpitYoke.localRotation = Quaternion.Slerp(_leftCockpitYoke.localRotation, targetRot, dt);
                Vector3 baseWorld = _leftCockpitYoke.parent != null ? _leftCockpitYoke.parent.TransformPoint(_leftYokeBasePos) : _leftYokeBasePos;
                _leftCockpitYoke.position = Vector3.Lerp(_leftCockpitYoke.position, baseWorld + worldPitchSlide, dt);
            }
            if (_rightCockpitYoke != null)
            {
                Quaternion targetRot = _rightYokeBaseRot * Quaternion.Euler(0f, 0f, -_input.Roll * 45f);
                _rightCockpitYoke.localRotation = Quaternion.Slerp(_rightCockpitYoke.localRotation, targetRot, dt);
                Vector3 baseWorld = _rightCockpitYoke.parent != null ? _rightCockpitYoke.parent.TransformPoint(_rightYokeBasePos) : _rightYokeBasePos;
                _rightCockpitYoke.position = Vector3.Lerp(_rightCockpitYoke.position, baseWorld + worldPitchSlide, dt);
            }
        }

        public void TriggerCrash()
        {
            if (IsCrashed)
            {
                return;
            }

            IsCrashed = true;
            IsStalling = false;
            if (_input != null)
            {
                _input.SetThrottleImmediate(0f);
            }
        }

        public void ResetAircraft()
        {
            IsCrashed = false;
            IsStalling = false;
            if (_input != null)
            {
                _input.SetThrottleImmediate(0f);
                _input.ResetFlaps();
            }

            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);

            LandingDetector detector = GetComponent<LandingDetector>();
            if (detector != null)
            {
                detector.ResetLandingState();
            }
        }

        public void SetReferences(
            AircraftStats stats,
            Transform propeller,
            Transform visualRoot,
            Transform leftAileron = null,
            Transform rightAileron = null,
            Transform elevator = null,
            Transform rudder = null)
        {
            _stats = stats;
            _propellerTransform = propeller;
            _visualModelRoot = visualRoot;
            _leftAileron = leftAileron;
            _rightAileron = rightAileron;
            _elevator = elevator;
            _rudder = rudder;
        }

        private static float NormalizeAngle(float angle)
        {
            angle %= 360f;
            if (angle > 180f) angle -= 360f;
            return angle;
        }
    }
}
