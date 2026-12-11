using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BushPilot.Input
{
    /// <summary>
    /// Action-Based Flight Input Adapter using Unity's New Input System (FlightInputActions.inputactions).
    /// Clones the InputActionAsset into an isolated runtime instance so it never conflicts with project-wide actions.
    /// </summary>
    public class FlightInputAdapter : MonoBehaviour
    {
        [Header("New Input System Asset")]
        [SerializeField] private InputActionAsset _inputActionsAsset;

        [Header("Calibration & Feel")]
        [SerializeField] [Range(0f, 0.35f)] private float _deadzone = 0.08f;
        [SerializeField] [Range(0.3f, 2.0f)] private float _sensitivity = 1.0f;
        [SerializeField] private float _throttleStepRate = 0.45f;
        [SerializeField] private bool _invertPitch = false;
        [SerializeField] private bool _invertThrottleSlider = true;

        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        public float Yaw { get; private set; }
        public float Throttle { get; private set; }
        public bool IsBraking { get; private set; }
        public int FlapIndex { get; private set; }
        public int FlapAngleDegrees => FlapIndex * 15;

        public bool CameraSwitchPressed { get; private set; }
        public bool ResetPressed { get; private set; }
        public bool PausePressed { get; private set; }
        public bool FlapsCycledThisFrame { get; private set; }
        public bool DropCargoPressed { get; private set; }

        public bool IsJoystickConnected => Joystick.current != null;
        public string ActiveDeviceName { get; private set; } = "Keyboard";

        public event Action<int> OnFlapsChanged;
        public event Action OnCameraSwitchTriggered;
        public event Action OnResetTriggered;
        public event Action OnPauseTriggered;
        public event Action OnDropCargoTriggered;

        private readonly JoystickThrottleReader _sliderReader = new JoystickThrottleReader();
        private InputActionAsset _runtimeAsset;
        private InputActionMap _flightMap;
        private InputAction _pitch, _roll, _yaw, _throttleStep, _throttleSlider;
        private InputAction _brake, _cycleFlaps, _switchCamera, _reset, _pause, _dropCargo;

        private bool _camQueued, _resetQueued, _pauseQueued, _flapsQueued, _dropQueued;

        private void Awake() => InitializeActions();

        private void OnEnable()
        {
            InitializeActions();
            _flightMap?.Enable();
            BindCallbacks(true);
            InputSystem.onDeviceChange += HandleDeviceChange;
        }

        private void OnDisable()
        {
            BindCallbacks(false);
            _flightMap?.Disable();
            InputSystem.onDeviceChange -= HandleDeviceChange;
        }

        private void OnDestroy()
        {
            BindCallbacks(false);
            _flightMap?.Disable();
            if (_runtimeAsset != null)
            {
                _runtimeAsset.Disable();
                Destroy(_runtimeAsset);
                _runtimeAsset = null;
            }
            _flightMap = null;
        }

        private void InitializeActions()
        {
            if (_flightMap != null) return;

            InputActionAsset source = _inputActionsAsset != null ? _inputActionsAsset : InputSystem.actions;
            if (source != null)
            {
                _runtimeAsset = Instantiate(source);
                _flightMap = _runtimeAsset.FindActionMap("Flight", false);
            }
            if (_flightMap == null)
            {
                Debug.LogError("[FlightInputAdapter] Missing 'Flight' ActionMap. Assign FlightInputActions.inputactions.");
                return;
            }

            _pitch = _flightMap.FindAction("Pitch", false);
            _roll = _flightMap.FindAction("Roll", false);
            _yaw = _flightMap.FindAction("Yaw", false);
            _throttleStep = _flightMap.FindAction("ThrottleStep", false);
            _throttleSlider = _flightMap.FindAction("ThrottleSlider", false);
            _brake = _flightMap.FindAction("Brake", false);
            _cycleFlaps = _flightMap.FindAction("CycleFlaps", false);
            _switchCamera = _flightMap.FindAction("SwitchCamera", false);
            _reset = _flightMap.FindAction("Reset", false);
            _pause = _flightMap.FindAction("Pause", false);
            _dropCargo = _flightMap.FindAction("DropCargo", false);

            // Ensure DropCargo [G] / Joystick Button 4 exists even if an older .inputactions asset is assigned
            if (_dropCargo == null && !_flightMap.enabled)
            {
                _dropCargo = _flightMap.AddAction("DropCargo", InputActionType.Button);
                _dropCargo.AddBinding("<Keyboard>/g");
                _dropCargo.AddBinding("<Joystick>/button4");
            }
        }

        private void BindCallbacks(bool subscribe)
        {
            if (subscribe)
            {
                if (_switchCamera != null) _switchCamera.performed += HandleCamera;
                if (_reset != null) _reset.performed += HandleReset;
                if (_pause != null) _pause.performed += HandlePause;
                if (_cycleFlaps != null) _cycleFlaps.performed += HandleFlaps;
                if (_dropCargo != null) _dropCargo.performed += HandleDropCargo;
            }
            else
            {
                if (_switchCamera != null) _switchCamera.performed -= HandleCamera;
                if (_reset != null) _reset.performed -= HandleReset;
                if (_pause != null) _pause.performed -= HandlePause;
                if (_cycleFlaps != null) _cycleFlaps.performed -= HandleFlaps;
                if (_dropCargo != null) _dropCargo.performed -= HandleDropCargo;
            }
        }

        private void HandleCamera(InputAction.CallbackContext ctx) { _camQueued = true; TrackDevice(ctx.control?.device); OnCameraSwitchTriggered?.Invoke(); }
        private void HandleReset(InputAction.CallbackContext ctx) { _resetQueued = true; TrackDevice(ctx.control?.device); OnResetTriggered?.Invoke(); }
        private void HandlePause(InputAction.CallbackContext ctx) { _pauseQueued = true; TrackDevice(ctx.control?.device); OnPauseTriggered?.Invoke(); }
        private void HandleDropCargo(InputAction.CallbackContext ctx) { _dropQueued = true; TrackDevice(ctx.control?.device); OnDropCargoTriggered?.Invoke(); }

        private void HandleFlaps(InputAction.CallbackContext ctx)
        {
            _flapsQueued = true;
            FlapIndex = (FlapIndex + 1) % 3;
            TrackDevice(ctx.control?.device);
            OnFlapsChanged?.Invoke(FlapAngleDegrees);
        }

        private void HandleDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is not Joystick) return;
            if (change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected)
            {
                ActiveDeviceName = "Keyboard (Fallback)";
                _sliderReader.Reset();
            }
            else if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected)
            {
                ActiveDeviceName = device.displayName;
            }
        }

        private void Update()
        {
            ConsumeQueuedTriggers();

            float rawPitch = _pitch != null ? _pitch.ReadValue<float>() : 0f;
            float rawRoll = _roll != null ? _roll.ReadValue<float>() : 0f;
            float rawYaw = _yaw != null ? _yaw.ReadValue<float>() : 0f;

            if (_pitch?.activeControl != null) TrackDevice(_pitch.activeControl.device);
            else if (_roll?.activeControl != null) TrackDevice(_roll.activeControl.device);

            float curvedPitch = ApplyCurve(rawPitch);
            Pitch = _invertPitch ? -curvedPitch : curvedPitch;
            Roll = ApplyCurve(rawRoll);
            Yaw = ApplyCurve(rawYaw);

            float step = _throttleStep != null ? _throttleStep.ReadValue<float>() : 0f;
            if (Mathf.Abs(step) > 0.01f)
            {
                Throttle = Mathf.Clamp01(Throttle + step * _throttleStepRate * Time.deltaTime);
                TrackDevice(_throttleStep?.activeControl?.device);
            }

            if (_sliderReader.TryReadSliderDelta(_throttleSlider, _invertThrottleSlider, out float sliderVal))
            {
                Throttle = sliderVal;
                TrackDevice(Joystick.current);
            }

            IsBraking = _brake != null && _brake.IsPressed();
        }

        private void ConsumeQueuedTriggers()
        {
            CameraSwitchPressed = _camQueued; _camQueued = false;
            ResetPressed = _resetQueued; _resetQueued = false;
            PausePressed = _pauseQueued; _pauseQueued = false;
            FlapsCycledThisFrame = _flapsQueued; _flapsQueued = false;
            DropCargoPressed = _dropQueued; _dropQueued = false;
        }

        public void SetThrottleImmediate(float value) => Throttle = Mathf.Clamp01(value);

        public void ResetFlaps()
        {
            FlapIndex = 0;
            OnFlapsChanged?.Invoke(0);
        }

        private float ApplyCurve(float value)
        {
            float abs = Mathf.Abs(value);
            if (abs < _deadzone) return 0f;
            float norm = (abs - _deadzone) / (1f - _deadzone);
            return Mathf.Sign(value) * Mathf.Pow(Mathf.Clamp01(norm), 1f / Mathf.Max(0.3f, _sensitivity));
        }

        private void TrackDevice(InputDevice device)
        {
            if (device != null) ActiveDeviceName = device is Keyboard ? "Keyboard" : device.displayName;
        }
    }
}
