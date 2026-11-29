using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BushPilot.Input
{
    /// <summary>
    /// Action-Based Flight Input Adapter using Unity's New Input System (InputActionAsset & InputActionMap).
    /// Binds to the 'Flight' action map (Pitch, Roll, Yaw, ThrottleStep, ThrottleSlider, Brake, CycleFlaps, SwitchCamera, Reset, Pause).
    /// Supports both Keyboard and Logitech Extreme 3D Pro via InputAction bindings and AxisDeadzone processors.
    /// </summary>
    public class FlightInputAdapter : MonoBehaviour
    {
        [Header("New Input System Asset")]
        [Tooltip("Assign FlightInputActions or InputSystem_Actions asset. If empty, uses Project-Wide Actions or builds the Flight action map automatically.")]
        [SerializeField] private InputActionAsset _inputActionsAsset;

        [Header("Calibration & Feel")]
        [SerializeField] [Range(0f, 0.35f)] private float _deadzone = 0.08f;
        [SerializeField] [Range(0.3f, 2.0f)] private float _sensitivity = 1.0f;
        [SerializeField] private float _throttleStepRate = 0.45f;
        [SerializeField] private bool _invertPitch = false;
        [SerializeField] private bool _invertThrottleSlider = true;

        // Normalized Flight Control Outputs
        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        public float Yaw { get; private set; }
        public float Throttle { get; private set; }
        public bool IsBraking { get; private set; }

        // Flaps state: 0 = 0°, 1 = 15° (Takeoff/Approach), 2 = 30° (Full Landing Flaps)
        public int FlapIndex { get; private set; }
        public int FlapAngleDegrees => FlapIndex * 15;

        // One-frame discrete trigger flags (populated via InputAction.performed callbacks)
        public bool CameraSwitchPressed { get; private set; }
        public bool ResetPressed { get; private set; }
        public bool PausePressed { get; private set; }
        public bool FlapsCycledThisFrame { get; private set; }

        public bool IsJoystickConnected => Joystick.current != null;
        public string ActiveDeviceName { get; private set; } = "Keyboard";

        public event Action<int> OnFlapsChanged;
        public event Action OnCameraSwitchTriggered;
        public event Action OnResetTriggered;
        public event Action OnPauseTriggered;

        private InputActionAsset _runtimeAssetInstance;
        private InputActionMap _flightMap;
        private InputAction _pitchAction;
        private InputAction _rollAction;
        private InputAction _yawAction;
        private InputAction _throttleStepAction;
        private InputAction _throttleSliderAction;
        private InputAction _brakeAction;
        private InputAction _cycleFlapsAction;
        private InputAction _switchCameraAction;
        private InputAction _resetAction;
        private InputAction _pauseAction;

        private bool _cameraSwitchQueued;
        private bool _resetQueued;
        private bool _pauseQueued;
        private bool _flapsQueued;

        private float _lastSliderNormalized;
        private bool _sliderInitialized;

        private void Awake()
        {
            InitializeInputActions();
        }

        private void OnEnable()
        {
            if (_flightMap == null)
            {
                InitializeInputActions();
            }

            _flightMap?.Enable();
            SubscribeCallbacks();
            InputSystem.onDeviceChange += HandleDeviceChange;
        }

        private void OnDisable()
        {
            UnsubscribeCallbacks();
            _flightMap?.Disable();
            InputSystem.onDeviceChange -= HandleDeviceChange;
        }

        private void OnDestroy()
        {
            UnsubscribeCallbacks();
            if (_flightMap != null)
            {
                _flightMap.Disable();
            }
            if (_runtimeAssetInstance != null)
            {
                _runtimeAssetInstance.Disable();
                Destroy(_runtimeAssetInstance);
                _runtimeAssetInstance = null;
            }
            _flightMap = null;
        }

        private void InitializeInputActions()
        {
            if (_flightMap != null) return;

            // 1. Clone serialized asset (or Project-Wide InputSystem.actions) into a dedicated runtime instance
            // so enabling/disabling our Flight map never corrupts the shared project-wide InputActionState!
            InputActionAsset sourceAsset = _inputActionsAsset != null ? _inputActionsAsset : InputSystem.actions;
            if (sourceAsset != null)
            {
                _runtimeAssetInstance = Instantiate(sourceAsset);
                _flightMap = _runtimeAssetInstance.FindActionMap("Flight", false);
            }

            // 2. If not found in asset, construct the canonical Action Map so it never fails at runtime
            if (_flightMap == null)
            {
                _flightMap = BuildRuntimeFlightActionMap();
            }

            _pitchAction = _flightMap.FindAction("Pitch", false);
            _rollAction = _flightMap.FindAction("Roll", false);
            _yawAction = _flightMap.FindAction("Yaw", false);
            _throttleStepAction = _flightMap.FindAction("ThrottleStep", false);
            _throttleSliderAction = _flightMap.FindAction("ThrottleSlider", false);
            _brakeAction = _flightMap.FindAction("Brake", false);
            _cycleFlapsAction = _flightMap.FindAction("CycleFlaps", false);
            _switchCameraAction = _flightMap.FindAction("SwitchCamera", false);
            _resetAction = _flightMap.FindAction("Reset", false);
            _pauseAction = _flightMap.FindAction("Pause", false);

            // Ensure CycleFlaps exists (only add while disabled so InputActionState stays valid)
            if (_cycleFlapsAction == null && !_flightMap.enabled)
            {
                _cycleFlapsAction = _flightMap.AddAction("CycleFlaps", InputActionType.Button);
                _cycleFlapsAction.AddBinding("<Keyboard>/v");
                _cycleFlapsAction.AddBinding("<Joystick>/button2");
            }
        }

        private void SubscribeCallbacks()
        {
            if (_switchCameraAction != null) _switchCameraAction.performed += OnSwitchCameraPerformed;
            if (_resetAction != null) _resetAction.performed += OnResetPerformed;
            if (_pauseAction != null) _pauseAction.performed += OnPausePerformed;
            if (_cycleFlapsAction != null) _cycleFlapsAction.performed += OnCycleFlapsPerformed;
        }

        private void UnsubscribeCallbacks()
        {
            if (_switchCameraAction != null) _switchCameraAction.performed -= OnSwitchCameraPerformed;
            if (_resetAction != null) _resetAction.performed -= OnResetPerformed;
            if (_pauseAction != null) _pauseAction.performed -= OnPausePerformed;
            if (_cycleFlapsAction != null) _cycleFlapsAction.performed -= OnCycleFlapsPerformed;
        }

        private void OnSwitchCameraPerformed(InputAction.CallbackContext ctx)
        {
            _cameraSwitchQueued = true;
            UpdateActiveDevice(ctx.control?.device);
            OnCameraSwitchTriggered?.Invoke();
        }

        private void OnResetPerformed(InputAction.CallbackContext ctx)
        {
            _resetQueued = true;
            UpdateActiveDevice(ctx.control?.device);
            OnResetTriggered?.Invoke();
        }

        private void OnPausePerformed(InputAction.CallbackContext ctx)
        {
            _pauseQueued = true;
            UpdateActiveDevice(ctx.control?.device);
            OnPauseTriggered?.Invoke();
        }

        private void OnCycleFlapsPerformed(InputAction.CallbackContext ctx)
        {
            _flapsQueued = true;
            FlapIndex = (FlapIndex + 1) % 3; // Cycles 0° -> 15° -> 30° -> 0°
            UpdateActiveDevice(ctx.control?.device);
            OnFlapsChanged?.Invoke(FlapAngleDegrees);
        }

        private void HandleDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is Joystick && (change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected))
            {
                ActiveDeviceName = "Keyboard (Fallback)";
                _sliderInitialized = false;
            }
            else if (device is Joystick && (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected))
            {
                ActiveDeviceName = device.displayName;
            }
        }

        private void Update()
        {
            // Consume queued event-driven button triggers for this frame
            CameraSwitchPressed = _cameraSwitchQueued;
            ResetPressed = _resetQueued;
            PausePressed = _pauseQueued;
            FlapsCycledThisFrame = _flapsQueued;

            _cameraSwitchQueued = false;
            _resetQueued = false;
            _pauseQueued = false;
            _flapsQueued = false;

            // Read continuous Value actions via InputAction.ReadValue<float>()
            float rawPitch = _pitchAction != null ? _pitchAction.ReadValue<float>() : 0f;
            float rawRoll = _rollAction != null ? _rollAction.ReadValue<float>() : 0f;
            float rawYaw = _yawAction != null ? _yawAction.ReadValue<float>() : 0f;

            if (_pitchAction?.activeControl != null) UpdateActiveDevice(_pitchAction.activeControl.device);
            else if (_rollAction?.activeControl != null) UpdateActiveDevice(_rollAction.activeControl.device);

            float processedPitch = ApplyCurveAndDeadzone(rawPitch);
            Pitch = _invertPitch ? -processedPitch : processedPitch;
            Roll = ApplyCurveAndDeadzone(rawRoll);
            Yaw = ApplyCurveAndDeadzone(rawYaw);

            // Step Throttle Action (R/F or Shift/Ctrl composite axis)
            float throttleStep = _throttleStepAction != null ? _throttleStepAction.ReadValue<float>() : 0f;
            if (Mathf.Abs(throttleStep) > 0.01f)
            {
                Throttle = Mathf.Clamp01(Throttle + throttleStep * _throttleStepRate * Time.deltaTime);
                if (_throttleStepAction?.activeControl != null)
                {
                    UpdateActiveDevice(_throttleStepAction.activeControl.device);
                }
            }

            // Analog Throttle Slider Action (Logitech Extreme 3D Pro base lever)
            if (IsJoystickConnected)
            {
                float rawSlider = 0f;
                bool hasSliderValue = false;

                // 1. Read via New Input System InputAction first
                if (_throttleSliderAction != null && _throttleSliderAction.activeControl != null)
                {
                    rawSlider = _throttleSliderAction.ReadValue<float>();
                    hasSliderValue = true;
                }
                // 2. Fallback to direct AxisControl on Joystick.current if the InputAction asset binding path didn't match this HID layout
                else if (Joystick.current != null)
                {
                    string[] sliderPaths = { "slider", "throttle", "dial", "z" };
                    foreach (string path in sliderPaths)
                    {
                        if (path == "z" && Joystick.current.twist != null && Joystick.current.twist.name == "z")
                        {
                            continue;
                        }
                        if (Joystick.current.TryGetChildControl<UnityEngine.InputSystem.Controls.AxisControl>(path) is var axis && axis != null)
                        {
                            rawSlider = axis.ReadValue();
                            hasSliderValue = true;
                            break;
                        }
                    }
                }

                if (hasSliderValue)
                {
                    // Logitech Extreme 3D Pro slider reports [-1..+1] (or [0..1] depending on driver)
                    float normalized = (rawSlider + 1f) * 0.5f;
                    normalized = Mathf.Clamp01(normalized);
                    if (_invertThrottleSlider)
                    {
                        normalized = 1f - normalized;
                    }

                    if (!_sliderInitialized)
                    {
                        _lastSliderNormalized = normalized;
                        _sliderInitialized = true;
                    }
                    else if (Mathf.Abs(normalized - _lastSliderNormalized) > 0.012f)
                    {
                        Throttle = normalized;
                        _lastSliderNormalized = normalized;
                        if (Joystick.current != null) ActiveDeviceName = Joystick.current.displayName;
                    }
                }
            }
            else
            {
                _sliderInitialized = false;
            }

            IsBraking = _brakeAction != null && _brakeAction.IsPressed();
        }

        public void SetThrottleImmediate(float value)
        {
            Throttle = Mathf.Clamp01(value);
        }

        public void ResetFlaps()
        {
            FlapIndex = 0;
            OnFlapsChanged?.Invoke(0);
        }

        private float ApplyCurveAndDeadzone(float value)
        {
            float abs = Mathf.Abs(value);
            if (abs < _deadzone)
            {
                return 0f;
            }

            float normalized = (abs - _deadzone) / (1f - _deadzone);
            float curved = Mathf.Pow(Mathf.Clamp01(normalized), 1f / Mathf.Max(0.3f, _sensitivity));
            return Mathf.Sign(value) * curved;
        }

        private void UpdateActiveDevice(InputDevice device)
        {
            if (device == null) return;
            ActiveDeviceName = device is Keyboard ? "Keyboard" : device.displayName;
        }

        private InputActionMap BuildRuntimeFlightActionMap()
        {
            string deadzoneProc = $"AxisDeadzone(min={_deadzone.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},max=0.95)";
            InputActionMap map = new InputActionMap("Flight");

            InputAction pitch = map.AddAction("Pitch", InputActionType.Value);
            pitch.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/s")
                .With("Positive", "<Keyboard>/w");
            pitch.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/downArrow")
                .With("Positive", "<Keyboard>/upArrow");
            pitch.AddBinding("<Joystick>/stick/y").WithProcessor(deadzoneProc);
            pitch.AddBinding("<Gamepad>/leftStick/y").WithProcessor(deadzoneProc);

            InputAction roll = map.AddAction("Roll", InputActionType.Value);
            roll.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/a")
                .With("Positive", "<Keyboard>/d");
            roll.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/leftArrow")
                .With("Positive", "<Keyboard>/rightArrow");
            roll.AddBinding("<Joystick>/stick/x").WithProcessor(deadzoneProc);
            roll.AddBinding("<Gamepad>/leftStick/x").WithProcessor(deadzoneProc);

            InputAction yaw = map.AddAction("Yaw", InputActionType.Value);
            yaw.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/q")
                .With("Positive", "<Keyboard>/e");
            yaw.AddBinding("<Joystick>/twist").WithProcessor(deadzoneProc);
            yaw.AddBinding("<Joystick>/rz").WithProcessor(deadzoneProc);

            InputAction throttleStep = map.AddAction("ThrottleStep", InputActionType.Value);
            throttleStep.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/f")
                .With("Positive", "<Keyboard>/r");
            throttleStep.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/leftCtrl")
                .With("Positive", "<Keyboard>/leftShift");

            InputAction throttleSlider = map.AddAction("ThrottleSlider", InputActionType.Value);
            throttleSlider.AddBinding("<Joystick>/slider");

            InputAction brake = map.AddAction("Brake", InputActionType.Button);
            brake.AddBinding("<Keyboard>/space");
            brake.AddBinding("<Joystick>/trigger");

            InputAction flaps = map.AddAction("CycleFlaps", InputActionType.Button);
            flaps.AddBinding("<Keyboard>/v");
            flaps.AddBinding("<Joystick>/button2");

            InputAction cam = map.AddAction("SwitchCamera", InputActionType.Button);
            cam.AddBinding("<Keyboard>/c");
            cam.AddBinding("<Joystick>/button3");

            InputAction reset = map.AddAction("Reset", InputActionType.Button);
            reset.AddBinding("<Keyboard>/t");
            reset.AddBinding("<Keyboard>/backspace");
            reset.AddBinding("<Joystick>/button5");

            InputAction pause = map.AddAction("Pause", InputActionType.Button);
            pause.AddBinding("<Keyboard>/escape");

            return map;
        }
    }
}
