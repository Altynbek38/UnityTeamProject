using BushPilot.Flight;
using UnityEngine;

namespace BushPilot.VFX
{
    /// <summary>
    /// Dynamically toggles between Golden-Hour Alpine Sunset and Severe Overcast Storm IFR
    /// (skybox swap, atmospheric fog density, sun intensity, and crosswind gusts).
    /// </summary>
    public class WeatherSystem : MonoBehaviour
    {
        [SerializeField] private Material _clearSunsetSkybox;
        [SerializeField] private Material _stormOvercastSkybox;
        [SerializeField] private Light _sunLight;

        private WindController _wind;
        private Material _initialSkybox;

        public bool IsStormActive { get; private set; }

        private void Awake()
        {
            _initialSkybox = RenderSettings.skybox;
            if (_sunLight == null)
            {
                foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l.type == LightType.Directional) { _sunLight = l; break; }
                }
            }
        }

        public void SetWeather(bool stormMode)
        {
            IsStormActive = stormMode;
            if (_wind == null) _wind = FindFirstObjectByType<WindController>();
            _wind?.SetStormMode(stormMode);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;

            if (stormMode)
            {
                if (_stormOvercastSkybox != null) RenderSettings.skybox = _stormOvercastSkybox;
                RenderSettings.fogColor = new Color(0.42f, 0.47f, 0.52f);
                RenderSettings.fogDensity = 0.0018f;
                if (_sunLight != null) { _sunLight.intensity = 0.55f; _sunLight.color = new Color(0.72f, 0.78f, 0.86f); }
            }
            else
            {
                Material clearSky = _clearSunsetSkybox != null ? _clearSunsetSkybox : _initialSkybox;
                if (clearSky != null) RenderSettings.skybox = clearSky;
                RenderSettings.fogColor = new Color(0.76f, 0.72f, 0.68f);
                RenderSettings.fogDensity = 0.00038f;
                if (_sunLight != null) { _sunLight.intensity = 1.35f; _sunLight.color = new Color(1.0f, 0.90f, 0.74f); }
            }

            DynamicGI.UpdateEnvironment();
        }

        public void AssignSkyboxes(Material clearSky, Material stormSky)
        {
            _clearSunsetSkybox = clearSky;
            _stormOvercastSkybox = stormSky;
        }
    }
}
