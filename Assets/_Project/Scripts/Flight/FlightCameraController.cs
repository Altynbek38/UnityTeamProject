using BushPilot.Input;
using UnityEngine;

namespace BushPilot.Flight
{
    public class FlightCameraController : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform _target;
        [SerializeField] private FlightInputAdapter _inputAdapter;

        [Header("Camera Presets (Press [C] or Joystick Button 3)")]
        [SerializeField] private Vector3[] _cameraOffsets = new Vector3[]
        {
            new Vector3(0f, 2.35f, -7.8f),     // 0: Chase Cam (Close)
            new Vector3(0f, 3.8f, -12.5f),     // 1: Chase Cam (Wide)
            new Vector3(-0.25f, 1.48f, 1.82f), // 2: Cockpit Pilot Seat (Captain left seat: ahead of headrests Z=1.62, behind yoke Z=2.33, above dash Y=1.40)
            new Vector3(0f, 1.56f, 2.88f)      // 3: Nose / Hood Propeller View (above cowling behind propeller Z=4.20)
        };

        [SerializeField] private float _positionSmoothSpeed = 9f;
        [SerializeField] private float _rotationSmoothSpeed = 7f;

        private int _currentPresetIndex;
        private float _shakeIntensity;
        private float _shakeTimer;
        private LandingDetector _landingDetector;

        public string CurrentViewName => _currentPresetIndex switch
        {
            0 => "Chase Cam (Close)",
            1 => "Chase Cam (Wide)",
            2 => "Cockpit (Pilot Seat)",
            _ => "Hood / Nose Cam"
        };

        private void Start()
        {
            // Ensure 4 camera presets exist even if scene serialized an older 3-element array
            if (_cameraOffsets == null || _cameraOffsets.Length < 4)
            {
                _cameraOffsets = new Vector3[]
                {
                    new Vector3(0f, 2.35f, -7.8f),
                    new Vector3(0f, 3.8f, -12.5f),
                    new Vector3(-0.25f, 1.48f, 1.82f),
                    new Vector3(0f, 1.56f, 2.88f)
                };
            }
            else
            {
                // Exact Cessna 172 cabin eye coordinates (headrests end at Z=1.62, pilot yoke at X=-0.25 Z=2.33, dash top Y=1.40)
                _cameraOffsets[2] = new Vector3(-0.25f, 1.48f, 1.82f);
                _cameraOffsets[3] = new Vector3(0f, 1.56f, 2.88f);
            }

            if (_target == null)
            {
                AircraftController aircraft = FindFirstObjectByType<AircraftController>();
                if (aircraft != null)
                {
                    _target = aircraft.transform;
                    _inputAdapter = aircraft.Input;
                }
            }

            if (_target != null)
            {
                _landingDetector = _target.GetComponent<LandingDetector>();
                if (_landingDetector != null)
                {
                    _landingDetector.OnTouchdownEvaluated += HandleTouchdownShake;
                }
            }
        }

        private void OnDestroy()
        {
            if (_landingDetector != null)
            {
                _landingDetector.OnTouchdownEvaluated -= HandleTouchdownShake;
            }
        }

        private void HandleTouchdownShake(LandingGrade grade, float verticalSpeed, float angle)
        {
            float baseImpulse = grade switch
            {
                LandingGrade.Perfect => 0.08f,
                LandingGrade.Good => 0.18f,
                LandingGrade.Hard => 0.42f,
                LandingGrade.Crash => 0.85f,
                _ => 0.1f
            };
            TriggerShake(baseImpulse + Mathf.Clamp(verticalSpeed * 0.03f, 0f, 0.4f), grade == LandingGrade.Crash ? 0.65f : 0.35f);
        }

        public void TriggerShake(float intensity, float duration = 0.35f)
        {
            _shakeIntensity = intensity;
            _shakeTimer = duration;
        }

        private void Update()
        {
            if (_inputAdapter != null && _inputAdapter.CameraSwitchPressed)
            {
                _currentPresetIndex = (_currentPresetIndex + 1) % _cameraOffsets.Length;
            }
        }

        private void LateUpdate()
        {
            if (_target == null || _cameraOffsets == null || _cameraOffsets.Length == 0)
            {
                return;
            }

            Vector3 offset = _cameraOffsets[_currentPresetIndex];

            // Cockpit Pilot Seat (2) or Nose/Hood View (3): lock directly to airframe with subtle head-shake on touchdown
            if (_currentPresetIndex >= 2)
            {
                Vector3 cockpitPos = _target.TransformPoint(offset);
                if (_shakeTimer > 0f)
                {
                    _shakeTimer -= Time.deltaTime;
                    cockpitPos += Random.insideUnitSphere * (_shakeIntensity * 0.35f * Mathf.Clamp01(_shakeTimer * 3f));
                }
                transform.position = cockpitPos;
                // Slight downward tilt (+3.5° X) in cockpit puts the runway horizon in the windshield while keeping the pilot yoke & gauges in frame
                transform.rotation = _currentPresetIndex == 2
                    ? _target.rotation * Quaternion.Euler(3.5f, 0f, 0f)
                    : _target.rotation * Quaternion.Euler(2.0f, 0f, 0f);
                return;
            }

            // Third-person chase camera
            Vector3 desiredPosition = _target.TransformPoint(offset);
            transform.position = Vector3.Lerp(transform.position, desiredPosition, _positionSmoothSpeed * Time.deltaTime);

            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                transform.position += Random.insideUnitSphere * (_shakeIntensity * Mathf.Clamp01(_shakeTimer * 3f));
            }

            Vector3 lookPoint = _target.position + _target.forward * 14f + Vector3.up * 1.0f;
            Quaternion desiredRotation = Quaternion.LookRotation(lookPoint - transform.position, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, _rotationSmoothSpeed * Time.deltaTime);
        }

        public void SetTarget(Transform target, FlightInputAdapter inputAdapter)
        {
            _target = target;
            _inputAdapter = inputAdapter;
        }
    }
}
