using BushPilot.Input;
using UnityEngine;

namespace BushPilot.Flight
{
    /// <summary>
    /// Flight camera controller with 4 pilot views (Close Chase, Wide Chase, Pilot Cockpit, Hood),
    /// dynamic speed FOV, subtle turn banking, touchdown shake, and a cinematic Main Menu orbit mode.
    /// </summary>
    public class FlightCameraController : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform _target;
        [SerializeField] private FlightInputAdapter _inputAdapter;

        [Header("Camera Presets (Press [C] or Joystick Button 3)")]
        [SerializeField] private Vector3[] _cameraOffsets =
        {
            new Vector3(0f, 2.45f, -8.2f),     // 0: Chase Cam (Close)
            new Vector3(0f, 3.85f, -12.8f),    // 1: Chase Cam (Wide)
            new Vector3(-0.25f, 1.48f, 1.82f), // 2: Cockpit Pilot Seat
            new Vector3(0f, 1.56f, 2.88f)      // 3: Hood / Nose Cam
        };

        [SerializeField] private float _positionSmoothSpeed = 10f;
        [SerializeField] private float _rotationSmoothSpeed = 8f;

        private Camera _cam;
        private AircraftController _aircraft;
        private LandingDetector _landingDetector;
        private int _currentPresetIndex;
        private float _shakeIntensity;
        private float _shakeTimer;
        private float _orbitAngle = 32f;

        public bool IsMenuOrbitMode { get; set; }

        public string CurrentViewName => _currentPresetIndex switch
        {
            0 => "Chase Cam (Close)",
            1 => "Chase Cam (Wide)",
            2 => "Cockpit (Pilot Seat)",
            _ => "Hood / Nose Cam"
        };

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            if (_cam != null && _cam.farClipPlane < 9000f)
                _cam.farClipPlane = 9000f;
        }

        private void Start()
        {
            EnsurePresets();
            if (_target == null)
            {
                _aircraft = FindFirstObjectByType<AircraftController>();
                if (_aircraft != null) { _target = _aircraft.transform; _inputAdapter = _aircraft.Input; }
            }
            else
            {
                _aircraft = _target.GetComponent<AircraftController>();
            }

            if (_target != null)
            {
                _landingDetector = _target.GetComponent<LandingDetector>();
                if (_landingDetector != null) _landingDetector.OnTouchdownEvaluated += HandleTouchdownShake;
            }
        }

        private void OnDestroy()
        {
            if (_landingDetector != null) _landingDetector.OnTouchdownEvaluated -= HandleTouchdownShake;
        }

        private void EnsurePresets()
        {
            if (_cameraOffsets == null || _cameraOffsets.Length < 4)
            {
                _cameraOffsets = new[]
                {
                    new Vector3(0f, 2.45f, -8.2f),
                    new Vector3(0f, 3.85f, -12.8f),
                    new Vector3(-0.25f, 1.48f, 1.82f),
                    new Vector3(0f, 1.56f, 2.88f)
                };
            }
            else
            {
                _cameraOffsets[2] = new Vector3(-0.25f, 1.48f, 1.82f);
                _cameraOffsets[3] = new Vector3(0f, 1.56f, 2.88f);
            }
        }

        private void HandleTouchdownShake(LandingGrade grade, float verticalSpeed, float angle)
        {
            float impulse = grade switch
            {
                LandingGrade.Perfect => 0.08f,
                LandingGrade.Good => 0.18f,
                LandingGrade.Hard => 0.42f,
                LandingGrade.Crash => 0.85f,
                _ => 0.1f
            };
            TriggerShake(impulse + Mathf.Clamp(verticalSpeed * 0.03f, 0f, 0.4f), grade == LandingGrade.Crash ? 0.65f : 0.35f);
        }

        public void TriggerShake(float intensity, float duration = 0.35f)
        {
            _shakeIntensity = intensity;
            _shakeTimer = duration;
        }

        private void Update()
        {
            if (IsMenuOrbitMode) return;
            if (_inputAdapter != null && _inputAdapter.CameraSwitchPressed)
                _currentPresetIndex = (_currentPresetIndex + 1) % _cameraOffsets.Length;
        }

        private void LateUpdate()
        {
            if (_target == null || _cameraOffsets == null || _cameraOffsets.Length == 0) return;

            if (IsMenuOrbitMode)
            {
                UpdateMenuOrbitCamera();
                return;
            }

            UpdateDynamicFov();
            Vector3 offset = _cameraOffsets[_currentPresetIndex];

            if (_currentPresetIndex >= 2)
            {
                Vector3 pos = _target.TransformPoint(offset) + SampleShake(0.35f);
                transform.position = pos;
                transform.rotation = _currentPresetIndex == 2
                    ? _target.rotation * Quaternion.Euler(3.5f, 0f, 0f)
                    : _target.rotation * Quaternion.Euler(2.0f, 0f, 0f);
                return;
            }

            // Chase Cam with smooth speed pullback and subtle roll-follow
            float speedRatio = _aircraft != null ? Mathf.Clamp01(_aircraft.ForwardSpeed / 50f) : 0f;
            Vector3 dynamicOffset = offset + new Vector3(0f, 0.15f * speedRatio, -1.2f * speedRatio);
            Vector3 desiredPos = _target.TransformPoint(dynamicOffset);
            transform.position = Vector3.Lerp(transform.position, desiredPos, _positionSmoothSpeed * Time.deltaTime) + SampleShake(1f);

            Vector3 lookPoint = _target.position + _target.forward * 16f + Vector3.up * 0.85f;
            Vector3 rollUp = Vector3.Lerp(Vector3.up, _target.up, 0.18f);
            Quaternion desiredRot = Quaternion.LookRotation(lookPoint - transform.position, rollUp);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, _rotationSmoothSpeed * Time.deltaTime);
        }

        private void UpdateMenuOrbitCamera()
        {
            _orbitAngle += 9f * Time.unscaledDeltaTime;
            float rad = _orbitAngle * Mathf.Deg2Rad;
            Vector3 orbitPos = _target.position + new Vector3(Mathf.Sin(rad) * 10.5f, 2.9f, Mathf.Cos(rad) * 10.5f);
            transform.position = Vector3.Lerp(transform.position, orbitPos, 4f * Time.unscaledDeltaTime);

            // Frame aircraft slightly right of center so the Main Menu panel on the left stays clean
            Vector3 lookTarget = _target.position + Vector3.up * 1.1f - transform.right * 1.4f;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookTarget - transform.position, Vector3.up), 5f * Time.unscaledDeltaTime);
            if (_cam != null) _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 52f, 4f * Time.unscaledDeltaTime);
        }

        private void UpdateDynamicFov()
        {
            if (_cam == null || _aircraft == null) return;
            float baseFov = _currentPresetIndex >= 2 ? 64f : 60f;
            float speedBonus = _currentPresetIndex >= 2 ? 6f : 14f;
            float targetFov = baseFov + Mathf.Clamp01(_aircraft.ForwardSpeed / 50f) * speedBonus;
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, 4f * Time.deltaTime);
        }

        private Vector3 SampleShake(float scale)
        {
            if (_shakeTimer <= 0f) return Vector3.zero;
            _shakeTimer -= Time.deltaTime;
            return Random.insideUnitSphere * (_shakeIntensity * scale * Mathf.Clamp01(_shakeTimer * 3f));
        }
    }
}
