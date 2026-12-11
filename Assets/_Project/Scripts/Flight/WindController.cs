using UnityEngine;

namespace BushPilot.Flight
{
    /// <summary>
    /// Simulates dynamic mountain crosswind and gentle altitude turbulence.
    /// Applies realistic sideways wind drift and subtle roll gusts when airborne.
    /// </summary>
    [RequireComponent(typeof(AircraftController))]
    public class WindController : MonoBehaviour
    {
        [SerializeField] private float _baseWindKnots = 9f;
        [SerializeField] private float _gustAmplitudeKnots = 5f;
        [SerializeField] private float _windForceScale = 0.75f;
        [SerializeField] private float _turbulenceTorque = 3.2f;

        private AircraftController _aircraft;
        private float _baseWindAngleDeg = 65f;
        private bool _stormMode;

        public float CurrentWindKnots { get; private set; }
        public float WindHeadingDeg { get; private set; }
        public Vector3 WindDirectionWorld { get; private set; }

        public void SetStormMode(bool storm)
        {
            _stormMode = storm;
        }

        private void Awake()
        {
            _aircraft = GetComponent<AircraftController>();
        }

        private void FixedUpdate()
        {
            if (_aircraft == null || _aircraft.Rb == null || _aircraft.IsCrashed) return;

            float t = Time.time;
            float gust = (Mathf.PerlinNoise(t * 0.18f, 1.3f) - 0.5f) * 2f;
            float shiftDeg = (Mathf.PerlinNoise(t * 0.05f, 7.1f) - 0.5f) * 40f;

            float baseKts = _stormMode ? 21f : _baseWindKnots;
            float gustAmp = _stormMode ? 9f : _gustAmplitudeKnots;
            WindHeadingDeg = (_baseWindAngleDeg + shiftDeg + 360f) % 360f;
            CurrentWindKnots = Mathf.Max(2f, baseKts + gust * gustAmp);
            WindDirectionWorld = Quaternion.Euler(0f, WindHeadingDeg, 0f) * Vector3.forward;

            if (_aircraft.IsGrounded) return;

            // Stronger gusts higher up near mountain ridges (and much punchier in Storm IFR contracts!)
            float altitudeFactor = Mathf.Clamp01(_aircraft.Altitude / 60f);
            float stormMult = _stormMode ? 1.6f : 1.0f;
            float forceMag = CurrentWindKnots * _windForceScale * stormMult * (0.4f + 0.6f * altitudeFactor);
            _aircraft.Rb.AddForce(WindDirectionWorld * forceMag, ForceMode.Force);

            if (_aircraft.Altitude > 30f || _stormMode)
            {
                float bumpX = (Mathf.PerlinNoise(t * 1.4f, 3.7f) - 0.5f) * 2f;
                float bumpZ = (Mathf.PerlinNoise(t * 1.6f, 9.2f) - 0.5f) * 2f;
                _aircraft.Rb.AddRelativeTorque(new Vector3(bumpX, 0f, bumpZ) * (_turbulenceTorque * stormMult * (0.35f + 0.65f * altitudeFactor)), ForceMode.Force);
            }
        }

        public string GetWindArrowGlyph()
        {
            int octant = Mathf.RoundToInt(WindHeadingDeg / 45f) % 8;
            return octant switch
            {
                0 => "↑",
                1 => "↗",
                2 => "→",
                3 => "↘",
                4 => "↓",
                5 => "↙",
                6 => "←",
                _ => "↖"
            };
        }
    }
}
