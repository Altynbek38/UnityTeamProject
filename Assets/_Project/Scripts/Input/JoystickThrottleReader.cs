using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace BushPilot.Input
{
    /// <summary>
    /// Reads and normalizes the analog throttle slider on physical joysticks (e.g. Logitech Extreme 3D Pro).
    /// Only overrides throttle when the physical lever moves past a small threshold so keyboard R/F still works.
    /// </summary>
    public class JoystickThrottleReader
    {
        private static readonly string[] FallbackSliderPaths = { "slider", "throttle", "dial", "z" };

        private float _lastNormalized;
        private bool _initialized;

        public void Reset()
        {
            _initialized = false;
        }

        public bool TryReadSliderDelta(InputAction sliderAction, bool invert, out float newThrottle)
        {
            newThrottle = 0f;
            if (Joystick.current == null)
            {
                _initialized = false;
                return false;
            }

            if (!TryReadRawValue(sliderAction, out float raw))
            {
                return false;
            }

            float normalized = Mathf.Clamp01((raw + 1f) * 0.5f);
            if (invert) normalized = 1f - normalized;

            if (!_initialized)
            {
                _lastNormalized = normalized;
                _initialized = true;
                return false;
            }

            if (Mathf.Abs(normalized - _lastNormalized) > 0.012f)
            {
                _lastNormalized = normalized;
                newThrottle = normalized;
                return true;
            }

            return false;
        }

        private static bool TryReadRawValue(InputAction sliderAction, out float rawValue)
        {
            if (sliderAction != null && sliderAction.activeControl != null)
            {
                rawValue = sliderAction.ReadValue<float>();
                return true;
            }

            Joystick stick = Joystick.current;
            foreach (string path in FallbackSliderPaths)
            {
                if (path == "z" && stick.twist != null && stick.twist.name == "z") continue;

                AxisControl axis = stick.TryGetChildControl<AxisControl>(path);
                if (axis != null)
                {
                    rawValue = axis.ReadValue();
                    return true;
                }
            }

            rawValue = 0f;
            return false;
        }
    }
}
