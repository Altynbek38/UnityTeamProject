using BushPilot.Missions;
using BushPilot.VFX;
using UnityEngine;

namespace BushPilot.Flight
{
    /// <summary>
    /// Lightweight facade that initializes the aircraft's modular VFX subsystems:
    /// AircraftEffects (wingtip trails & tire smoke), WaypointArrowIndicator, and PapiLightsController.
    /// </summary>
    public class FlightVisualEffects : MonoBehaviour
    {
        public void Initialize(AircraftController aircraft, LandingDetector detector, MissionManager missionManager)
        {
            AircraftEffects effects = GetComponent<AircraftEffects>() ?? gameObject.AddComponent<AircraftEffects>();
            effects.Initialize(aircraft, detector);

            WaypointArrowIndicator arrow = GetComponent<WaypointArrowIndicator>() ?? gameObject.AddComponent<WaypointArrowIndicator>();
            arrow.Initialize(aircraft.transform, missionManager);

            PapiLightsController papi = GetComponent<PapiLightsController>() ?? gameObject.AddComponent<PapiLightsController>();
            papi.Initialize(aircraft.transform, missionManager);
        }
    }
}
