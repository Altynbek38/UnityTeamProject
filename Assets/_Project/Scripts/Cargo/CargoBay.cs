using System;
using BushPilot.Flight;
using UnityEngine;

namespace BushPilot.Cargo
{
    /// <summary>
    /// Manages cargo loaded inside the aircraft: applies real weight to Rigidbody mass,
    /// tracks cargo integrity under flight stress / hard landings, and tracks contract timer & airdrop status.
    /// </summary>
    [RequireComponent(typeof(AircraftController))]
    public class CargoBay : MonoBehaviour
    {
        private const float KgToRigidbodyMassFactor = 0.016f;

        [SerializeField] private CargoContract[] _availableContracts;

        private AircraftController _aircraft;
        private LandingDetector _landingDetector;

        public CargoContract[] AvailableContracts => _availableContracts;
        public CargoContract ActiveContract { get; private set; }
        public int SelectedContractIndex { get; private set; }
        public bool IsCargoOnBoard { get; private set; }
        public float IntegrityPercent { get; private set; } = 100f;
        public float ElapsedSeconds { get; private set; }
        public bool TimerRunning { get; private set; }
        public bool IsAirdropDropped { get; private set; }
        public bool IsAirdropLanded { get; private set; }
        public float AirdropDistanceMeters { get; private set; } = 999f;
        public string AirdropGradeLabel { get; private set; } = string.Empty;
        public bool IsLakeReconCompleted { get; private set; }
        public float LakeReconProgress { get; private set; }

        private float _volatileOverbankTimer;

        public float CurrentCargoWeightKg => IsCargoOnBoard && ActiveContract != null ? ActiveContract.weightKg : 0f;

        public event Action<CargoContract> OnContractSelected;
        public event Action<float> OnIntegrityDamaged;
        public event Action<float, string> OnAirdropScored;
        public event Action<string> OnVolatileDetonated;

        private void Awake()
        {
            _aircraft = GetComponent<AircraftController>();
            _landingDetector = GetComponent<LandingDetector>();

            if (_availableContracts == null || _availableContracts.Length == 0)
            {
                _availableContracts = CargoContract.CreateDefaultPresets();
            }

            SelectContract(0);
        }

        private void OnEnable()
        {
            if (_landingDetector != null)
                _landingDetector.OnTouchdownEvaluated += HandleTouchdownDamage;
        }

        private void OnDisable()
        {
            if (_landingDetector != null)
                _landingDetector.OnTouchdownEvaluated -= HandleTouchdownDamage;
        }

        private void Update()
        {
            if (_aircraft == null || _aircraft.IsCrashed) return;

            if (!TimerRunning && !_aircraft.IsGrounded && ActiveContract != null)
            {
                TimerRunning = true;
            }

            if (TimerRunning)
            {
                ElapsedSeconds += Time.deltaTime;
                CheckFlightStressDamage();
            }
        }

        public void SelectContract(int index)
        {
            if (_availableContracts == null || _availableContracts.Length == 0) return;
            SelectedContractIndex = Mathf.Clamp(index, 0, _availableContracts.Length - 1);
            ActiveContract = _availableContracts[SelectedContractIndex];
            ResetCargo();
            OnContractSelected?.Invoke(ActiveContract);
        }

        public void ResetCargo()
        {
            IsCargoOnBoard = ActiveContract != null;
            IntegrityPercent = 100f;
            ElapsedSeconds = 0f;
            TimerRunning = false;
            IsAirdropDropped = false;
            IsAirdropLanded = false;
            AirdropDistanceMeters = 999f;
            AirdropGradeLabel = string.Empty;
            IsLakeReconCompleted = false;
            LakeReconProgress = 0f;
            _volatileOverbankTimer = 0f;
            ApplyCargoMass();
        }

        public void ReleaseAirdropCargo()
        {
            if (!IsCargoOnBoard) return;
            IsCargoOnBoard = false;
            IsAirdropDropped = true;
            ApplyCargoMass(); // Plane becomes noticeably lighter immediately after dropping the crate!
        }

        public void RecordAirdropResult(float distanceMeters, string gradeLabel)
        {
            IsAirdropLanded = true;
            AirdropDistanceMeters = distanceMeters;
            AirdropGradeLabel = gradeLabel;
            OnAirdropScored?.Invoke(distanceMeters, gradeLabel);
        }

        public void StopTimer()
        {
            TimerRunning = false;
        }

        private void ApplyCargoMass()
        {
            if (_aircraft == null || _aircraft.Rb == null) return;
            float addedMass = CurrentCargoWeightKg * KgToRigidbodyMassFactor;
            _aircraft.Rb.mass = _aircraft.BaseMass + addedMass;
        }

        private void CheckFlightStressDamage()
        {
            if (!IsCargoOnBoard || ActiveContract == null || _aircraft.IsGrounded) return;

            float roll = Mathf.Abs(_aircraft.CurrentRollAngle);

            // Volatile Nitro rule: banking past 48 deg for 1.5s detonates cargo!
            if (ActiveContract.IsVolatile)
            {
                if (roll > 48f)
                {
                    _volatileOverbankTimer += Time.deltaTime;
                    ApplyDamage(28f * Time.deltaTime);
                    if (_volatileOverbankTimer >= 1.5f || IntegrityPercent <= 1f)
                    {
                        IntegrityPercent = 0f;
                        OnVolatileDetonated?.Invoke("VOLATILE NITRO DETONATED (Bank angle exceeded 48°!)");
                        return;
                    }
                }
                else
                {
                    _volatileOverbankTimer = Mathf.Max(0f, _volatileOverbankTimer - Time.deltaTime);
                }
            }
            else if (roll > 55f)
            {
                float dmg = (roll - 55f) * 0.25f * ActiveContract.fragility * Time.deltaTime;
                ApplyDamage(dmg);
            }

            // Timber Lake Low-Altitude Recon rule: fly < 68m over Timber Lake (-560, 640) for 3 seconds
            if (ActiveContract.IsLakeRecon && !IsLakeReconCompleted)
            {
                float distToLake = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(-560f, 640f));
                if (distToLake < 340f && _aircraft.Altitude < 68f)
                {
                    LakeReconProgress = Mathf.Clamp01(LakeReconProgress + Time.deltaTime / 3.0f);
                    if (LakeReconProgress >= 1f) IsLakeReconCompleted = true;
                }
                else
                {
                    // Three CONTINUOUS seconds in the survey corridor are required.
                    LakeReconProgress = 0f;
                }
            }
        }

        private void HandleTouchdownDamage(LandingGrade grade, float verticalSpeed, float tiltAngle)
        {
            if (!IsCargoOnBoard || ActiveContract == null) return;

            if (ActiveContract.IsVolatile && grade == LandingGrade.Hard)
            {
                IntegrityPercent = 0f;
                OnVolatileDetonated?.Invoke("VOLATILE NITRO DETONATED ON HARD LANDING!");
                return;
            }

            float dmg = grade switch
            {
                LandingGrade.Crash => 100f,
                LandingGrade.Hard => (18f + verticalSpeed * 3f) * (0.4f + ActiveContract.fragility),
                LandingGrade.Good => verticalSpeed > 3.2f ? 6f * ActiveContract.fragility : 0f,
                _ => 0f
            };

            if (dmg > 0.1f) ApplyDamage(dmg);
        }

        private void ApplyDamage(float amount)
        {
            float scaled = amount * BushPilot.Progression.PilotProgression.CargoDamageMultiplier;
            float prev = IntegrityPercent;
            IntegrityPercent = Mathf.Clamp(IntegrityPercent - scaled, 0f, 100f);
            if (prev - IntegrityPercent > 0.2f) OnIntegrityDamaged?.Invoke(IntegrityPercent);
        }
    }
}
