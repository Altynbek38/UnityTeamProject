using BushPilot.Flight;
using UnityEngine;

namespace BushPilot.VFX
{
    /// <summary>
    /// Renders wingtip condensation trails during high-speed/banked flight
    /// and emits tire smoke bursts when touching down on the runway.
    /// </summary>
    public class AircraftEffects : MonoBehaviour
    {
        private AircraftController _aircraft;
        private LandingDetector _landingDetector;
        private TrailRenderer _leftTrail;
        private TrailRenderer _rightTrail;
        private ParticleSystem _touchdownSmoke;

        public void Initialize(AircraftController aircraft, LandingDetector detector)
        {
            _aircraft = aircraft;
            _landingDetector = detector;

            _leftTrail = CreateWingTrail("WingTrail_Left", new Vector3(-5.85f, 0.65f, 0.1f));
            _rightTrail = CreateWingTrail("WingTrail_Right", new Vector3(5.85f, 0.65f, 0.1f));
            BuildTouchdownSmoke();

            if (_landingDetector != null)
                _landingDetector.OnTouchdownEvaluated += HandleTouchdown;
        }

        private void OnDestroy()
        {
            if (_landingDetector != null)
                _landingDetector.OnTouchdownEvaluated -= HandleTouchdown;
        }

        private void Update()
        {
            if (_aircraft == null || _leftTrail == null || _rightTrail == null) return;

            bool emit = !_aircraft.IsGrounded && !_aircraft.IsCrashed
                        && (_aircraft.ForwardSpeed > 18f || Mathf.Abs(_aircraft.CurrentRollAngle) > 15f);
            _leftTrail.emitting = emit;
            _rightTrail.emitting = emit;
        }

        private void HandleTouchdown(LandingGrade grade, float verticalSpeed, float angle)
        {
            if (_touchdownSmoke == null || _aircraft == null) return;

            int burstCount = grade switch
            {
                LandingGrade.Perfect => 18,
                LandingGrade.Good => 28,
                LandingGrade.Hard => 45,
                LandingGrade.Crash => 75,
                _ => 20
            };

            _touchdownSmoke.transform.position = _aircraft.transform.position + Vector3.down * 0.45f;
            _touchdownSmoke.Emit(burstCount);
        }

        private TrailRenderer CreateWingTrail(string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_aircraft.transform, false);
            go.transform.localPosition = localPos;

            TrailRenderer tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.75f;
            tr.minVertexDistance = 0.2f;
            tr.startWidth = 0.14f;
            tr.endWidth = 0f;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;

            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            tr.material = new Material(shader);

            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.92f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.32f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = grad;
            tr.emitting = false;
            return tr;
        }

        private void BuildTouchdownSmoke()
        {
            GameObject smokeObj = new GameObject("TouchdownTireSmoke_VFX");
            smokeObj.transform.SetParent(_aircraft.transform, false);
            smokeObj.transform.localPosition = new Vector3(0f, -0.5f, 0f);

            _touchdownSmoke = smokeObj.AddComponent<ParticleSystem>();
            var main = _touchdownSmoke.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startColor = new Color(0.88f, 0.88f, 0.88f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = _touchdownSmoke.emission;
            emission.enabled = false;

            var shape = _touchdownSmoke.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.2f, 0.2f, 1.2f);

            ParticleSystemRenderer psr = smokeObj.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null) psr.material = new Material(shader);
        }
    }
}
