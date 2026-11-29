using System;
using UnityEngine;

namespace BushPilot.Flight
{
    public enum LandingGrade
    {
        None = 0,
        Perfect = 1,
        Good = 2,
        Hard = 3,
        Crash = 4
    }

    /// <summary>
    /// Marker component placed on Runway / Landing Zone colliders.
    /// </summary>
    public class LandingZone : MonoBehaviour
    {
        [Tooltip("Display name of this airstrip or runway.")]
        public string runwayName = "Main Bush Airstrip";

        [Tooltip("Whether this runway is the target destination for the active mission.")]
        public bool isDestinationRunway = true;
    }

    /// <summary>
    /// Evaluates touchdown vertical speed, bank/pitch angle, and subsequent full stop on a LandingZone.
    /// Also detects off-runway terrain crashes and provides human-readable crash diagnostics.
    /// </summary>
    [RequireComponent(typeof(AircraftController))]
    public class LandingDetector : MonoBehaviour
    {
        private AircraftController _aircraft;

        public LandingGrade LastTouchdownGrade { get; private set; } = LandingGrade.None;
        public LandingGrade FinalConfirmedGrade { get; private set; } = LandingGrade.None;
        public float LastTouchdownVerticalSpeed { get; private set; }
        public float LastTouchdownAngle { get; private set; }
        public string LastCrashReason { get; private set; } = string.Empty;
        public bool IsOnLandingZone { get; private set; }
        public LandingZone CurrentLandingZone { get; private set; }

        public event Action<LandingGrade, float, float> OnTouchdownEvaluated;
        public event Action<LandingGrade, LandingZone> OnLandingConfirmed;

        private bool _hasLeftGroundSinceSpawn;
        private float _airborneTimer;

        private void Awake()
        {
            _aircraft = GetComponent<AircraftController>();
        }

        private void Start()
        {
            AutoRegisterPartnerRunwayMeshes();
        }

        /// <summary>
        /// Ensures any 3D imported runway models (e.g. 'runway1') placed in the scene have a collider and LandingZone attached.
        /// </summary>
        private void AutoRegisterPartnerRunwayMeshes()
        {
            foreach (GameObject go in FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            {
                if (go.name.IndexOf("runway", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                // Skip objects that already have LandingZone on themselves or parent
                if (go.GetComponentInParent<LandingZone>() != null)
                {
                    continue;
                }

                // Ensure it has a collider so the plane can land on it
                if (go.GetComponentInChildren<Collider>() == null)
                {
                    MeshFilter mf = go.GetComponentInChildren<MeshFilter>();
                    if (mf != null)
                    {
                        mf.gameObject.AddComponent<MeshCollider>();
                    }
                }

                LandingZone zone = go.AddComponent<LandingZone>();
                zone.runwayName = go.name;
                zone.isDestinationRunway = go.transform.position.z > 400f;
            }
        }

        private void Update()
        {
            if (_aircraft == null || _aircraft.IsCrashed)
            {
                return;
            }

            if (!_aircraft.IsGrounded)
            {
                _airborneTimer += Time.deltaTime;
                if (_airborneTimer > 1.2f)
                {
                    _hasLeftGroundSinceSpawn = true;
                }
            }
            else
            {
                _airborneTimer = 0f;
            }

            // Confirm completed landing once aircraft slows down to a stop on the runway after touchdown
            if (_hasLeftGroundSinceSpawn &&
                IsOnLandingZone &&
                LastTouchdownGrade != LandingGrade.None &&
                LastTouchdownGrade != LandingGrade.Crash &&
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
            if (_aircraft == null || _aircraft.IsCrashed)
            {
                return;
            }

            LandingZone zone = ResolveLandingZone(collision.collider);
            float impactVerticalSpeed = Mathf.Abs(collision.relativeVelocity.y);
            float maxTilt = Mathf.Max(Mathf.Abs(_aircraft.CurrentRollAngle), Mathf.Abs(_aircraft.CurrentPitchAngle));

            AircraftStats stats = _aircraft.Stats;
            float hardSpeedLimit = stats != null ? stats.hardMaxVerticalSpeed : 7.5f;
            float safeAngleLimit = stats != null ? stats.maxSafeLandingAngle : 22f;

            // If hitting non-runway obstacle/terrain at high speed or steep angle after takeoff -> Crash
            if (zone == null)
            {
                if (_hasLeftGroundSinceSpawn)
                {
                    string hitName = collision.collider.gameObject.name;
                    if (hitName.IndexOf("Tower", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        hitName.IndexOf("Hangar", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        RegisterCrash(impactVerticalSpeed, maxTilt, $"Collided with building ({hitName})");
                        return;
                    }

                    if (impactVerticalSpeed > hardSpeedLimit)
                    {
                        RegisterCrash(impactVerticalSpeed, maxTilt, $"Hard off-runway impact ({impactVerticalSpeed:F1} m/s)");
                        return;
                    }

                    if (maxTilt > safeAngleLimit)
                    {
                        RegisterCrash(impactVerticalSpeed, maxTilt, $"Wing/Nose strike on terrain ({maxTilt:F0}° tilt)");
                        return;
                    }

                    if (collision.relativeVelocity.magnitude > 16f)
                    {
                        RegisterCrash(impactVerticalSpeed, maxTilt, "Off-runway high-speed terrain collision");
                        return;
                    }
                }
                return;
            }

            IsOnLandingZone = true;
            CurrentLandingZone = zone;

            if (!_hasLeftGroundSinceSpawn)
            {
                return;
            }

            LastTouchdownVerticalSpeed = impactVerticalSpeed;
            LastTouchdownAngle = maxTilt;

            if (impactVerticalSpeed > hardSpeedLimit)
            {
                RegisterCrash(impactVerticalSpeed, maxTilt, $"Excessive descent rate ({impactVerticalSpeed:F1} m/s > {hardSpeedLimit:F1} m/s)");
                return;
            }

            if (maxTilt > safeAngleLimit)
            {
                RegisterCrash(impactVerticalSpeed, maxTilt, $"Unsafe bank/pitch angle ({maxTilt:F0}° > {safeAngleLimit:F0}°)");
                return;
            }

            float perfectSpeed = stats != null ? stats.perfectMaxVerticalSpeed : 2.2f;
            float goodSpeed = stats != null ? stats.goodMaxVerticalSpeed : 4.5f;
            float perfectAngle = stats != null ? stats.perfectMaxAngle : 7f;

            if (impactVerticalSpeed <= perfectSpeed && maxTilt <= perfectAngle)
            {
                LastTouchdownGrade = LandingGrade.Perfect;
            }
            else if (impactVerticalSpeed <= goodSpeed)
            {
                LastTouchdownGrade = LandingGrade.Good;
            }
            else
            {
                LastTouchdownGrade = LandingGrade.Hard;
            }

            OnTouchdownEvaluated?.Invoke(LastTouchdownGrade, impactVerticalSpeed, maxTilt);
        }

        private void OnCollisionStay(Collision collision)
        {
            LandingZone zone = ResolveLandingZone(collision.collider);
            if (zone != null)
            {
                IsOnLandingZone = true;
                CurrentLandingZone = zone;
            }
        }

        private void OnCollisionExit(Collision collision)
        {
            LandingZone zone = ResolveLandingZone(collision.collider);
            if (zone != null && zone == CurrentLandingZone)
            {
                IsOnLandingZone = false;
                CurrentLandingZone = null;
            }
        }

        private LandingZone ResolveLandingZone(Collider col)
        {
            if (col == null) return null;

            LandingZone zone = col.GetComponentInParent<LandingZone>();
            if (zone != null) return zone;

            // If touching a 3D runway mesh positioned near an existing destination LandingZone, link it
            if (col.gameObject.name.IndexOf("runway", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                foreach (LandingZone lz in FindObjectsByType<LandingZone>(FindObjectsSortMode.None))
                {
                    if (lz.isDestinationRunway) return lz;
                }
            }

            return null;
        }

        private void RegisterCrash(float verticalSpeed, float tiltAngle, string reason)
        {
            LastTouchdownVerticalSpeed = verticalSpeed;
            LastTouchdownAngle = tiltAngle;
            LastCrashReason = reason;
            LastTouchdownGrade = LandingGrade.Crash;
            FinalConfirmedGrade = LandingGrade.Crash;

            _aircraft.TriggerCrash();
            OnTouchdownEvaluated?.Invoke(LandingGrade.Crash, verticalSpeed, tiltAngle);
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
