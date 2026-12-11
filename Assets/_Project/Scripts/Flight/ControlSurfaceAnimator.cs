using BushPilot.Input;
using UnityEngine;

namespace BushPilot.Flight
{
    /// <summary>
    /// Animates propeller spin, wing ailerons, inner flaps, tail elevators,
    /// swept rudder, and interior cockpit steering yokes based on pilot inputs.
    /// </summary>
    public class ControlSurfaceAnimator : MonoBehaviour
    {
        private ControlSurfaceRig _rig;
        private float _maxAileron = 16f;
        private float _maxElevator = 18f;
        private float _maxRudder = 24f;

        private Quaternion _leftAilBase, _rightAilBase;
        private Quaternion _leftFlapBase, _rightFlapBase;
        private Quaternion _leftElevBase, _rightElevBase;
        private Quaternion _rudderBase;
        private Quaternion _leftYokeBaseRot, _rightYokeBaseRot;
        private Vector3 _leftYokeBasePos, _rightYokeBasePos;
        private bool _initialized;

        public void Initialize(ControlSurfaceRig rig, float maxAileron, float maxElevator, float maxRudder)
        {
            _rig = rig;
            _maxAileron = maxAileron;
            _maxElevator = maxElevator;
            _maxRudder = maxRudder;

            if (_rig.LeftAileron != null) _leftAilBase = _rig.LeftAileron.localRotation;
            if (_rig.RightAileron != null) _rightAilBase = _rig.RightAileron.localRotation;
            if (_rig.LeftFlap != null) _leftFlapBase = _rig.LeftFlap.localRotation;
            if (_rig.RightFlap != null) _rightFlapBase = _rig.RightFlap.localRotation;
            if (_rig.LeftElevator != null) _leftElevBase = _rig.LeftElevator.localRotation;
            if (_rig.RightElevator != null) _rightElevBase = _rig.RightElevator.localRotation;
            if (_rig.Rudder != null) _rudderBase = _rig.Rudder.localRotation;

            if (_rig.LeftYoke != null)
            {
                _leftYokeBaseRot = _rig.LeftYoke.localRotation;
                _leftYokeBasePos = _rig.LeftYoke.localPosition;
            }
            if (_rig.RightYoke != null)
            {
                _rightYokeBaseRot = _rig.RightYoke.localRotation;
                _rightYokeBasePos = _rig.RightYoke.localPosition;
            }

            _initialized = true;
        }

        public void Animate(FlightInputAdapter input, bool isCrashed)
        {
            if (!_initialized || isCrashed) return;

            float throttle = input != null ? input.Throttle : 0f;
            if (_rig.Propeller != null)
            {
                float rpm = Mathf.Lerp(450f, 2600f, throttle);
                _rig.Propeller.Rotate(Vector3.forward, rpm * Time.deltaTime, Space.Self);
            }

            if (input == null) return;

            float dt = 12f * Time.deltaTime;
            float flapDt = 6f * Time.deltaTime;
            float flapAngle = input.FlapAngleDegrees;

            // Outer ailerons (bank) and inner flaps (drop downward symmetrically)
            RotateTo(_rig.LeftAileron, _leftAilBase, Quaternion.Euler(input.Roll * _maxAileron, 0f, 0f), dt);
            RotateTo(_rig.RightAileron, _rightAilBase, Quaternion.Euler(-input.Roll * _maxAileron, 0f, 0f), dt);
            RotateTo(_rig.LeftFlap, _leftFlapBase, Quaternion.Euler(-flapAngle, 0f, 0f), flapDt);
            RotateTo(_rig.RightFlap, _rightFlapBase, Quaternion.Euler(-flapAngle, 0f, 0f), flapDt);

            // Tail elevators (pitch) and swept rudder (yaw)
            Quaternion elevOffset = Quaternion.Euler(-input.Pitch * _maxElevator, 0f, 0f);
            RotateTo(_rig.LeftElevator, _leftElevBase, elevOffset, dt);
            RotateTo(_rig.RightElevator, _rightElevBase, elevOffset, dt);
            RotateTo(_rig.Rudder, _rudderBase, Quaternion.Euler(0f, -input.Yaw * _maxRudder, 0f), dt);

            // Interior steering yokes (4cm world pitch slide + roll turn)
            Vector3 pitchSlide = -transform.forward * (input.Pitch * 0.04f);
            AnimateYoke(_rig.LeftYoke, _leftYokeBaseRot, _leftYokeBasePos, input.Roll, pitchSlide, dt);
            AnimateYoke(_rig.RightYoke, _rightYokeBaseRot, _rightYokeBasePos, input.Roll, pitchSlide, dt);
        }

        private static void RotateTo(Transform t, Quaternion baseRot, Quaternion offset, float speed)
        {
            if (t == null) return;
            t.localRotation = Quaternion.Slerp(t.localRotation, baseRot * offset, speed);
        }

        private static void AnimateYoke(Transform yoke, Quaternion baseRot, Vector3 basePos, float roll, Vector3 worldSlide, float speed)
        {
            if (yoke == null) return;
            yoke.localRotation = Quaternion.Slerp(yoke.localRotation, baseRot * Quaternion.Euler(0f, 0f, -roll * 45f), speed);
            Vector3 baseWorld = yoke.parent != null ? yoke.parent.TransformPoint(basePos) : basePos;
            yoke.position = Vector3.Lerp(yoke.position, baseWorld + worldSlide, speed);
        }
    }
}
