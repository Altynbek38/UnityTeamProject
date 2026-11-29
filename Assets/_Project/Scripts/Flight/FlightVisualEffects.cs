using BushPilot.Missions;
using UnityEngine;

namespace BushPilot.Flight
{
    /// <summary>
    /// Adds flight & landing immersion effects without requiring manual scene edits:
    /// 1. PAPI 4-Light Glide Slope Array beside the Destination Runway (2 White + 2 Red = ideal 3° approach).
    /// 2. 3D Floating Waypoint Compass Arrow above the aircraft pointing toward the active checkpoint or runway.
    /// 3. Wingtip Condensation Trails (TrailRenderer) during high-speed maneuvers.
    /// 4. Tire Touchdown Smoke Bursts (ParticleSystem) on runway contact.
    /// </summary>
    public class FlightVisualEffects : MonoBehaviour
    {
        private AircraftController _aircraft;
        private LandingDetector _landingDetector;
        private MissionManager _missionManager;

        // 1. PAPI Lights
        private Transform _papiRoot;
        private Renderer[] _papiLightRenderers;
        private Light[] _papiPointLights;
        private readonly float[] _papiThresholdAngles = { 2.5f, 2.8f, 3.2f, 3.5f };

        // 2. 3D Compass Arrow above plane
        private Transform _compassArrowRoot;
        private Renderer[] _compassArrowRenderers;

        // 3. Wingtip Trails
        private TrailRenderer _leftWingTrail;
        private TrailRenderer _rightWingTrail;

        // 4. Touchdown Tire Smoke
        private ParticleSystem _touchdownSmokeParticles;

        public void Initialize(AircraftController aircraft, LandingDetector detector, MissionManager missionManager)
        {
            _aircraft = aircraft;
            _landingDetector = detector;
            _missionManager = missionManager;

            BuildWingtipTrails();
            BuildTouchdownSmoke();
            Build3DWaypointCompassArrow();
            BuildDestinationRunwayPapiLights();

            if (_landingDetector != null)
            {
                _landingDetector.OnTouchdownEvaluated += HandleTouchdownVfx;
            }
        }

        private void OnDestroy()
        {
            if (_landingDetector != null)
            {
                _landingDetector.OnTouchdownEvaluated -= HandleTouchdownVfx;
            }
        }

        private void Update()
        {
            if (_aircraft == null) return;

            UpdateWingtipTrails();
            Update3DCompassArrow();
            UpdatePapiGlideSlopeLights();
        }

        private void UpdateWingtipTrails()
        {
            if (_leftWingTrail == null || _rightWingTrail == null) return;

            // Emit wingtip trails when airborne at decent speed or during bank/pitch maneuvers
            bool emit = !_aircraft.IsGrounded && !_aircraft.IsCrashed &&
                        (_aircraft.ForwardSpeed > 18f || Mathf.Abs(_aircraft.CurrentRollAngle) > 15f);
            _leftWingTrail.emitting = emit;
            _rightWingTrail.emitting = emit;
        }

        private void Update3DCompassArrow()
        {
            if (_compassArrowRoot == null || _missionManager == null) return;

            Transform target = _missionManager.ActiveTargetTransform;
            if (target == null || _missionManager.CurrentState == MissionState.Success || _missionManager.CurrentState == MissionState.Failed)
            {
                if (_compassArrowRoot.gameObject.activeSelf) _compassArrowRoot.gameObject.SetActive(false);
                return;
            }

            if (!_compassArrowRoot.gameObject.activeSelf) _compassArrowRoot.gameObject.SetActive(true);

            // Hover smoothly above the cabin in world space so plane roll doesn't disorient the pointer
            _compassArrowRoot.position = _aircraft.transform.position + Vector3.up * 2.85f;

            Vector3 dir = target.position - _compassArrowRoot.position;
            if (dir.sqrMagnitude > 1f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                _compassArrowRoot.rotation = Quaternion.Slerp(_compassArrowRoot.rotation, targetRot, 14f * Time.deltaTime);
            }
        }

        private void UpdatePapiGlideSlopeLights()
        {
            if (_papiRoot == null || _papiLightRenderers == null || _aircraft == null) return;

            Vector3 toPlane = _aircraft.transform.position - _papiRoot.position;
            float horizontalDist = new Vector2(toPlane.x, toPlane.z).magnitude;
            if (horizontalDist < 1f) return;

            float glideAngleDeg = Mathf.Atan2(toPlane.y, horizontalDist) * Mathf.Rad2Deg;

            Color whiteGlow = new Color(1f, 0.98f, 0.90f);
            Color redGlow = new Color(1f, 0.12f, 0.08f);

            for (int i = 0; i < _papiLightRenderers.Length; i++)
            {
                bool isWhite = glideAngleDeg >= _papiThresholdAngles[i];
                Color c = isWhite ? whiteGlow : redGlow;

                Material mat = _papiLightRenderers[i].material;
                mat.color = c;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", c * 3.5f);
                }

                if (_papiPointLights != null && i < _papiPointLights.Length && _papiPointLights[i] != null)
                {
                    _papiPointLights[i].color = c;
                }
            }
        }

        private void HandleTouchdownVfx(LandingGrade grade, float verticalSpeed, float angle)
        {
            if (_touchdownSmokeParticles == null) return;

            int burstCount = grade switch
            {
                LandingGrade.Perfect => 18,
                LandingGrade.Good => 28,
                LandingGrade.Hard => 45,
                LandingGrade.Crash => 75,
                _ => 20
            };

            _touchdownSmokeParticles.transform.position = _aircraft.transform.position + Vector3.down * 0.45f;
            _touchdownSmokeParticles.Emit(burstCount);
        }

        private void BuildWingtipTrails()
        {
            _leftWingTrail = CreateSingleWingTrail("WingTrail_Left", new Vector3(-5.85f, 0.65f, 0.1f));
            _rightWingTrail = CreateSingleWingTrail("WingTrail_Right", new Vector3(5.85f, 0.65f, 0.1f));
        }

        private TrailRenderer CreateSingleWingTrail(string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_aircraft.transform, false);
            go.transform.localPosition = localPos;

            TrailRenderer tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.75f;
            tr.minVertexDistance = 0.2f;
            tr.startWidth = 0.14f;
            tr.endWidth = 0.0f;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            Material trailMat = new Material(shader);
            tr.material = trailMat;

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

            _touchdownSmokeParticles = smokeObj.AddComponent<ParticleSystem>();
            var main = _touchdownSmokeParticles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startColor = new Color(0.88f, 0.88f, 0.88f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = _touchdownSmokeParticles.emission;
            emission.enabled = false;

            var shape = _touchdownSmokeParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.2f, 0.2f, 1.2f);

            ParticleSystemRenderer psr = smokeObj.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                psr.material = new Material(shader);
            }
        }

        private void Build3DWaypointCompassArrow()
        {
            GameObject arrowRoot = new GameObject("Waypoint3DCompassArrow");
            _compassArrowRoot = arrowRoot.transform;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material arrowMat = new Material(shader);
            Color arrowColor = new Color(1f, 0.78f, 0.12f, 0.9f);
            arrowMat.color = arrowColor;
            if (arrowMat.HasProperty("_BaseColor")) arrowMat.SetColor("_BaseColor", arrowColor);

            // Sleek chevron arrow pointing +Z
            GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shaft.name = "ArrowShaft";
            shaft.transform.SetParent(_compassArrowRoot, false);
            shaft.transform.localPosition = new Vector3(0f, 0f, -0.25f);
            shaft.transform.localScale = new Vector3(0.22f, 0.08f, 0.85f);
            Destroy(shaft.GetComponent<Collider>());
            shaft.GetComponent<Renderer>().sharedMaterial = arrowMat;

            GameObject leftWing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leftWing.name = "ArrowHead_L";
            leftWing.transform.SetParent(_compassArrowRoot, false);
            leftWing.transform.localPosition = new Vector3(-0.22f, 0f, 0.22f);
            leftWing.transform.localRotation = Quaternion.Euler(0f, -38f, 0f);
            leftWing.transform.localScale = new Vector3(0.18f, 0.09f, 0.72f);
            Destroy(leftWing.GetComponent<Collider>());
            leftWing.GetComponent<Renderer>().sharedMaterial = arrowMat;

            GameObject rightWing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rightWing.name = "ArrowHead_R";
            rightWing.transform.SetParent(_compassArrowRoot, false);
            rightWing.transform.localPosition = new Vector3(0.22f, 0f, 0.22f);
            rightWing.transform.localRotation = Quaternion.Euler(0f, 38f, 0f);
            rightWing.transform.localScale = new Vector3(0.18f, 0.09f, 0.72f);
            Destroy(rightWing.GetComponent<Collider>());
            rightWing.GetComponent<Renderer>().sharedMaterial = arrowMat;

            _compassArrowRenderers = arrowRoot.GetComponentsInChildren<Renderer>();
        }

        private void BuildDestinationRunwayPapiLights()
        {
            LandingZone destRunway = _missionManager != null ? _missionManager.DestinationRunway : null;
            if (destRunway == null)
            {
                foreach (LandingZone lz in FindObjectsByType<LandingZone>(FindObjectsSortMode.None))
                {
                    if (lz.isDestinationRunway)
                    {
                        destRunway = lz;
                        break;
                    }
                }
            }

            if (destRunway == null) return;

            GameObject papiObj = new GameObject("PAPI_GlideSlope_Lights");
            _papiRoot = papiObj.transform;
            _papiRoot.SetParent(destRunway.transform, false);
            // Position PAPI array on the left side near the approach threshold of the runway
            _papiRoot.localPosition = new Vector3(-16.5f, 0.8f, -55f);
            _papiRoot.localRotation = Quaternion.identity;

            _papiLightRenderers = new Renderer[4];
            _papiPointLights = new Light[4];

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");

            for (int i = 0; i < 4; i++)
            {
                GameObject housing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                housing.name = $"PAPI_Unit_{i + 1}";
                housing.transform.SetParent(_papiRoot, false);
                housing.transform.localPosition = new Vector3(-i * 2.4f, 0f, 0f);
                housing.transform.localScale = new Vector3(1.1f, 0.6f, 1.1f);
                Destroy(housing.GetComponent<Collider>());

                GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                lamp.name = $"PAPI_Lamp_{i + 1}";
                lamp.transform.SetParent(housing.transform, false);
                lamp.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                lamp.transform.localScale = new Vector3(1.25f, 1.6f, 1.25f);
                Destroy(lamp.GetComponent<Collider>());

                Renderer r = lamp.GetComponent<Renderer>();
                r.material = new Material(litShader);
                _papiLightRenderers[i] = r;

                Light ptLight = lamp.AddComponent<Light>();
                ptLight.type = LightType.Point;
                ptLight.range = 18f;
                ptLight.intensity = 3.5f;
                _papiPointLights[i] = ptLight;
            }
        }
    }
}
