using BushPilot.Progression;
using UnityEngine;

namespace BushPilot.Flight
{
    /// <summary>
    /// Tracks aircraft fuel consumption based on engine throttle.
    /// Running at 100% throttle burns fuel much faster than cruising at 65%; empty tank cuts thrust.
    /// </summary>
    [RequireComponent(typeof(AircraftController))]
    public class FuelSystem : MonoBehaviour
    {
        [SerializeField] private float _baseCapacityLiters = 100f;
        [SerializeField] private float _idleBurnPerSec = 0.12f;
        [SerializeField] private float _maxThrottleBurnPerSec = 2.05f;

        private AircraftController _aircraft;

        public float MaxFuel => _baseCapacityLiters * PilotProgression.FuelCapacityMultiplier;
        public float CurrentFuel { get; private set; }
        public float FuelPercent => MaxFuel > 0.01f ? Mathf.Clamp01(CurrentFuel / MaxFuel) * 100f : 0f;
        public bool HasFuel => CurrentFuel > 0.05f;
        public bool IsLowFuel => FuelPercent < 20f;

        private void Awake()
        {
            _aircraft = GetComponent<AircraftController>();
            Refill();
        }

        private void OnEnable()
        {
            PilotProgression.OnProgressionChanged += HandleUpgradePurchased;
        }

        private void OnDisable()
        {
            PilotProgression.OnProgressionChanged -= HandleUpgradePurchased;
        }

        private void Update()
        {
            if (_aircraft == null || _aircraft.IsCrashed || _aircraft.IsControlsLocked) return;

            float throttle = _aircraft.Input != null ? _aircraft.Input.Throttle : 0f;
            if (_aircraft.IsGrounded && throttle < 0.05f) return;

            // Quadratic burn curve rewards realistic 65-75% cruise throttle instead of 100% full blast
            float burnRate = Mathf.Lerp(_idleBurnPerSec, _maxThrottleBurnPerSec, throttle * throttle);
            CurrentFuel = Mathf.Max(0f, CurrentFuel - burnRate * Time.deltaTime);
        }

        public void Refill()
        {
            CurrentFuel = MaxFuel;
        }

        public bool TryPaidRefuel(int cost)
        {
            if (FuelPercent >= 99f) return false;
            if (cost > 0 && !PilotProgression.TrySpend(cost)) return false;
            Refill();
            return true;
        }

        private void HandleUpgradePurchased()
        {
            if (_aircraft != null && _aircraft.IsGrounded) Refill();
        }
    }
}
