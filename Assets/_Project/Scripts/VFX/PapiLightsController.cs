using BushPilot.Flight;
using BushPilot.Missions;
using UnityEngine;

namespace BushPilot.VFX
{
    /// <summary>
    /// Precision Approach Path Indicator (PAPI): 4 glide-slope lights beside the destination runway.
    /// 2 White + 2 Red indicates the ideal 3-degree final approach angle.
    /// </summary>
    public class PapiLightsController : MonoBehaviour
    {
        private static readonly float[] ThresholdAngles = { 2.5f, 2.8f, 3.2f, 3.5f };

        private Transform _aircraft;
        private Transform _papiRoot;
        private Renderer[] _lampRenderers;
        private Light[] _pointLights;

        public void Initialize(Transform aircraft, MissionManager missionManager)
        {
            _aircraft = aircraft;
            LandingZone runway = FindDestinationRunway(missionManager);
            if (runway != null) BuildPapiArray(runway.transform);
        }

        public void RetargetRunway(LandingZone destinationRunway)
        {
            if (destinationRunway == null) return;
            if (_papiRoot != null)
            {
                _papiRoot.SetParent(destinationRunway.transform, false);
                _papiRoot.localPosition = new Vector3(-16.5f, 0.8f, -55f);
                _papiRoot.localRotation = Quaternion.identity;
            }
            else
            {
                BuildPapiArray(destinationRunway.transform);
            }
        }

        private void Update()
        {
            if (_papiRoot == null || _lampRenderers == null || _aircraft == null) return;

            Vector3 toPlane = _aircraft.position - _papiRoot.position;
            float horizontalDist = new Vector2(toPlane.x, toPlane.z).magnitude;
            if (horizontalDist < 1f) return;

            float glideDeg = Mathf.Atan2(toPlane.y, horizontalDist) * Mathf.Rad2Deg;
            Color whiteGlow = new Color(1f, 0.98f, 0.90f);
            Color redGlow = new Color(1f, 0.12f, 0.08f);

            for (int i = 0; i < _lampRenderers.Length; i++)
            {
                Color c = glideDeg >= ThresholdAngles[i] ? whiteGlow : redGlow;
                ApplyLampColor(_lampRenderers[i], _pointLights[i], c);
            }
        }

        private static void ApplyLampColor(Renderer renderer, Light pointLight, Color color)
        {
            Material mat = renderer.material;
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 3.5f);
            }
            if (pointLight != null) pointLight.color = color;
        }

        private static LandingZone FindDestinationRunway(MissionManager missionManager)
        {
            if (missionManager != null && missionManager.DestinationRunway != null)
                return missionManager.DestinationRunway;

            foreach (LandingZone lz in FindObjectsByType<LandingZone>(FindObjectsSortMode.None))
            {
                if (lz.isDestinationRunway) return lz;
            }
            return null;
        }

        private void BuildPapiArray(Transform runwayTransform)
        {
            GameObject root = new GameObject("PAPI_GlideSlope_Lights");
            _papiRoot = root.transform;
            _papiRoot.SetParent(runwayTransform, false);
            _papiRoot.localPosition = new Vector3(-16.5f, 0.8f, -55f);

            _lampRenderers = new Renderer[4];
            _pointLights = new Light[4];

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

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
                r.material = new Material(shader);
                _lampRenderers[i] = r;

                Light pt = lamp.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.range = 18f;
                pt.intensity = 3.5f;
                _pointLights[i] = pt;
            }
        }
    }
}
