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
}
