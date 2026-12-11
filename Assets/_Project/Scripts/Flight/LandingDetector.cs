using System;
using UnityEngine;

namespace BushPilot.Flight
{
    /// <summary>
    /// Evaluates touchdown vertical speed, bank/pitch angle, and full stop on a LandingZone.
    /// Also detects off-runway/building crashes and provides clear crash diagnostics.
    /// </summary>
    [RequireComponent(typeof(AircraftController))]
    public class LandingDetector : MonoBehaviour
    {
        private AircraftController _aircraft;
        private bool _hasLeftGroundSinceSpawn;
        private float _airborneTimer;

        public LandingGrade LastTouchdownGrade { get; private set; } = LandingGrade.None;
        public LandingGrade FinalConfirmedGrade { get; private set; } = LandingGrade.None;
        public float LastTouchdownVerticalSpeed { get; private set; }
        public float LastTouchdownAngle { get; private set; }
        public string LastCrashReason { get; private set; } = string.Empty;
        public bool IsOnLandingZone { get; private set; }
        public LandingZone CurrentLandingZone { get; private set; }

        public event Action<LandingGrade, float, float> OnTouchdownEvaluated;
        public event Action<LandingGrade, LandingZone> OnLandingConfirmed;

        private void Awake() => _aircraft = GetComponent<AircraftController>();
        private void Start() => RunwayColliderRegistrar.RegisterSceneRunways();

        private void Update()
        {
            if (_aircraft == null || _aircraft.IsCrashed) return;

            if (!_aircraft.IsGrounded)
            {
                _airborneTimer += Time.deltaTime;
                if (_airborneTimer > 1.2f) _hasLeftGroundSinceSpawn = true;
            }
            else
            {
                _airborneTimer = 0f;
            }

            if (_hasLeftGroundSinceSpawn && IsOnLandingZone &&
                LastTouchdownGrade != LandingGrade.None && LastTouchdownGrade != LandingGrade.Crash &&
                FinalConfirmedGrade == LandingGrade.None)
            {
                float stopThreshold = _aircraft.Stats != null ? _aircraft.Stats.fullStopSpeedThreshold : 2.0f;
                if (_aircraft.ForwardSpeed <= stopThreshold)
                {
                    FinalConfirmedGrade = LastTouchdownGrade;
                    OnLandingConfirmed?.Invoke(FinalConfirmedGrade, CurrentLandingZone);
                }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_aircraft == null || _aircraft.IsCrashed) return;

            LandingZone zone = RunwayColliderRegistrar.ResolveFromCollider(collision.collider);
            float verticalSpeed = Mathf.Abs(collision.relativeVelocity.y);
            float maxTilt = Mathf.Max(Mathf.Abs(_aircraft.CurrentRollAngle), Mathf.Abs(_aircraft.CurrentPitchAngle));

            AircraftStats stats = _aircraft.Stats;
            float hardLimit = stats != null ? stats.hardMaxVerticalSpeed : 7.5f;
            float angleLimit = stats != null ? stats.maxSafeLandingAngle : 22f;

            if (zone == null)
            {
                EvaluateOffRunwayImpact(collision, verticalSpeed, maxTilt, hardLimit, angleLimit);
                return;
            }

            IsOnLandingZone = true;
            CurrentLandingZone = zone;
            if (!_hasLeftGroundSinceSpawn) return;

            EvaluateRunwayTouchdown(stats, verticalSpeed, maxTilt, hardLimit, angleLimit);
        }

        private void EvaluateOffRunwayImpact(Collision col, float vSpeed, float tilt, float hardLimit, float angleLimit)
        {
            if (!_hasLeftGroundSinceSpawn) return;

            string hitName = col.collider.gameObject.name;
            if (hitName.IndexOf("Tower", StringComparison.OrdinalIgnoreCase) >= 0 ||
                hitName.IndexOf("Hangar", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                RegisterCrash(vSpeed, tilt, $"Collided with building ({hitName})");
            }
            else if (vSpeed > hardLimit)
            {
                RegisterCrash(vSpeed, tilt, $"Hard off-runway impact ({vSpeed:F1} m/s)");
            }
            else if (tilt > angleLimit)
            {
                RegisterCrash(vSpeed, tilt, $"Wing/Nose strike on terrain ({tilt:F0}° tilt)");
            }
            else if (col.relativeVelocity.magnitude > 16f)
            {
                RegisterCrash(vSpeed, tilt, "Off-runway high-speed terrain collision");
            }
        }

        private void EvaluateRunwayTouchdown(AircraftStats stats, float vSpeed, float tilt, float hardLimit, float angleLimit)
        {
            LastTouchdownVerticalSpeed = vSpeed;
            LastTouchdownAngle = tilt;

            if (vSpeed > hardLimit)
            {
                RegisterCrash(vSpeed, tilt, $"Excessive descent rate ({vSpeed:F1} m/s > {hardLimit:F1} m/s)");
                return;
            }
            if (tilt > angleLimit)
            {
                RegisterCrash(vSpeed, tilt, $"Unsafe bank/pitch angle ({tilt:F0}° > {angleLimit:F0}°)");
                return;
            }

            float perfectSpeed = stats != null ? stats.perfectMaxVerticalSpeed : 2.2f;
            float goodSpeed = stats != null ? stats.goodMaxVerticalSpeed : 4.5f;
            float perfectAngle = stats != null ? stats.perfectMaxAngle : 7f;

            if (vSpeed <= perfectSpeed && tilt <= perfectAngle) LastTouchdownGrade = LandingGrade.Perfect;
            else if (vSpeed <= goodSpeed) LastTouchdownGrade = LandingGrade.Good;
            else LastTouchdownGrade = LandingGrade.Hard;

            OnTouchdownEvaluated?.Invoke(LastTouchdownGrade, vSpeed, tilt);
        }

        private void OnCollisionStay(Collision collision)
        {
            LandingZone zone = RunwayColliderRegistrar.ResolveFromCollider(collision.collider);
            if (zone != null) { IsOnLandingZone = true; CurrentLandingZone = zone; }
        }

        private void OnCollisionExit(Collision collision)
        {
            LandingZone zone = RunwayColliderRegistrar.ResolveFromCollider(collision.collider);
            if (zone != null && zone == CurrentLandingZone) { IsOnLandingZone = false; CurrentLandingZone = null; }
        }

        private void RegisterCrash(float vSpeed, float tiltAngle, string reason)
        {
            LastTouchdownVerticalSpeed = vSpeed;
            LastTouchdownAngle = tiltAngle;
            LastCrashReason = reason;
            LastTouchdownGrade = LandingGrade.Crash;
            FinalConfirmedGrade = LandingGrade.Crash;
            _aircraft.TriggerCrash();
            OnTouchdownEvaluated?.Invoke(LandingGrade.Crash, vSpeed, tiltAngle);
        }

        public void ResetLandingState()
        {
            LastTouchdownGrade = LandingGrade.None;
            FinalConfirmedGrade = LandingGrade.None;
            LastTouchdownVerticalSpeed = 0f;
            LastTouchdownAngle = 0f;
            LastCrashReason = string.Empty;
            _hasLeftGroundSinceSpawn = false;
            _airborneTimer = 0f;
        }
    }
}
