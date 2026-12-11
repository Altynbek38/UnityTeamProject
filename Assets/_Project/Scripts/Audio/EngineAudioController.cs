using BushPilot.Flight;
using UnityEngine;

namespace BushPilot.Audio
{
    /// <summary>
    /// Dynamically modulates looping engine pitch/volume by throttle and wind volume by airspeed.
    /// Finds existing AudioSources on the aircraft or loads clips cleanly without overwriting partner setup.
    /// </summary>
    [RequireComponent(typeof(AircraftController))]
    public class EngineAudioController : MonoBehaviour
    {
        [SerializeField] private float _minEnginePitch = 0.72f;
        [SerializeField] private float _maxEnginePitch = 1.48f;
        [SerializeField] private float _maxEngineVolume = 0.42f;
        [SerializeField] private float _maxWindVolume = 0.28f;

        private AircraftController _aircraft;
        private AudioSource _engineSource;
        private AudioSource _windSource;

        private void Awake()
        {
            _aircraft = GetComponent<AircraftController>();
            FindExistingLoopSources();
        }

        private void FindExistingLoopSources()
        {
            foreach (AudioSource src in GetComponentsInChildren<AudioSource>())
            {
                if (src.clip == null) continue;
                string clipName = src.clip.name.ToLowerInvariant();
                if (clipName.Contains("engine")) _engineSource = src;
                else if (clipName.Contains("wind")) _windSource = src;
            }
        }

        private void Update()
        {
            if (_aircraft == null) return;

            if (_aircraft.IsCrashed)
            {
                FadeOut(_engineSource);
                FadeOut(_windSource);
                return;
            }

            float throttle = _aircraft.Input != null ? _aircraft.Input.Throttle : 0f;
            float speedRatio = Mathf.Clamp01(_aircraft.ForwardSpeed / 45f);

            if (_engineSource != null)
            {
                if (!_engineSource.isPlaying) { _engineSource.loop = true; _engineSource.Play(); }
                float targetPitch = Mathf.Lerp(_minEnginePitch, _maxEnginePitch, throttle * 0.8f + speedRatio * 0.2f);
                float targetVol = Mathf.Lerp(0.14f, _maxEngineVolume, throttle);
                _engineSource.pitch = Mathf.Lerp(_engineSource.pitch, targetPitch, 5f * Time.deltaTime);
                _engineSource.volume = Mathf.Lerp(_engineSource.volume, targetVol, 5f * Time.deltaTime);
            }

            if (_windSource != null)
            {
                if (!_windSource.isPlaying) { _windSource.loop = true; _windSource.Play(); }
                float targetWind = _aircraft.IsGrounded ? speedRatio * 0.08f : speedRatio * _maxWindVolume;
                _windSource.volume = Mathf.Lerp(_windSource.volume, targetWind, 4f * Time.deltaTime);
                _windSource.pitch = Mathf.Lerp(0.85f, 1.2f, speedRatio);
            }
        }

        private static void FadeOut(AudioSource src)
        {
            if (src != null) src.volume = Mathf.MoveTowards(src.volume, 0f, 1.2f * Time.deltaTime);
        }
    }
}
