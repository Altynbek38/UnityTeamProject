using System.Collections.Generic;
using BushPilot.Flight;
using UnityEngine;

namespace BushPilot.Missions
{
    /// <summary>
    /// Manages the network of playable airstrips across the valley (Valley Base, Timber Lake, Eagle Ridge, North Outpost).
    /// Tracks which airstrip the pilot is currently parked at and builds scenic curved routes to the next destination.
    /// </summary>
    public class AirstripNetwork : MonoBehaviour
    {
        private readonly List<LandingZone> _airstrips = new List<LandingZone>();

        public IReadOnlyList<LandingZone> Airstrips => _airstrips;
        public int CurrentAirstripIndex { get; private set; }
        public int DestinationAirstripIndex { get; private set; }

        public LandingZone CurrentAirstrip =>
            _airstrips.Count > 0 ? _airstrips[Mathf.Clamp(CurrentAirstripIndex, 0, _airstrips.Count - 1)] : null;

        public LandingZone DestinationAirstrip =>
            _airstrips.Count > 0 ? _airstrips[Mathf.Clamp(DestinationAirstripIndex, 0, _airstrips.Count - 1)] : null;

        private void Awake()
        {
            RefreshAirstrips();
        }

        public void RefreshAirstrips()
        {
            _airstrips.Clear();
            LandingZone[] found = FindObjectsByType<LandingZone>(FindObjectsSortMode.None);
            foreach (LandingZone lz in found)
            {
                if (lz == null || !lz.gameObject.activeInHierarchy) continue;
                // Deduplicate overlapping runway meshes within 80m of an already registered airstrip
                bool tooClose = false;
                foreach (LandingZone existing in _airstrips)
                {
                    if (Vector3.Distance(existing.transform.position, lz.transform.position) < 80f)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (!tooClose) _airstrips.Add(lz);
            }

            // Sort consistently by Z coordinate so Valley Base (Z=0) is always index 0
            _airstrips.Sort((a, b) => a.transform.position.z.CompareTo(b.transform.position.z));

            if (_airstrips.Count >= 2)
            {
                CurrentAirstripIndex = 0;
                DestinationAirstripIndex = _airstrips.Count - 1;
            }
        }

        public int ResolveDestinationIndex(int offset)
        {
            if (_airstrips.Count <= 1) return 0;
            int step = Mathf.Max(1, offset % _airstrips.Count);
            int idx = (CurrentAirstripIndex + step) % _airstrips.Count;
            if (idx == CurrentAirstripIndex) idx = (CurrentAirstripIndex + 1) % _airstrips.Count;
            return idx;
        }

        public float GetRouteDistanceKm(int originIdx, int destIdx)
        {
            if (_airstrips.Count <= 1) return 1.8f;
            Vector3 a = _airstrips[Mathf.Clamp(originIdx, 0, _airstrips.Count - 1)].transform.position;
            Vector3 b = _airstrips[Mathf.Clamp(destIdx, 0, _airstrips.Count - 1)].transform.position;
            // Curved route adds ~45% scenic detour over straight-line distance
            return Vector3.Distance(a, b) * 1.45f / 1000f;
        }

        public void SetArrivedAtAirstrip(LandingZone landedZone)
        {
            if (landedZone == null) return;
            for (int i = 0; i < _airstrips.Count; i++)
            {
                if (_airstrips[i] == landedZone || Vector3.Distance(_airstrips[i].transform.position, landedZone.transform.position) < 95f)
                {
                    CurrentAirstripIndex = i;
                    return;
                }
            }
        }

        public LandingZone ConfigureFlightLeg(int destIdx, AircraftController aircraft, List<Checkpoint> checkpoints)
        {
            if (_airstrips.Count == 0) RefreshAirstrips();
            if (_airstrips.Count == 0) return null;

            DestinationAirstripIndex = Mathf.Clamp(destIdx, 0, _airstrips.Count - 1);
            if (_airstrips.Count > 1 && DestinationAirstripIndex == CurrentAirstripIndex)
                DestinationAirstripIndex = (CurrentAirstripIndex + 1) % _airstrips.Count;

            for (int i = 0; i < _airstrips.Count; i++)
                _airstrips[i].isDestinationRunway = (i == DestinationAirstripIndex);

            LandingZone origin = CurrentAirstrip;
            LandingZone dest = DestinationAirstrip;

            // Place aircraft neatly on the departure threshold of the CURRENT airstrip facing down the runway
            if (aircraft != null && origin != null)
            {
                Vector3 toDest = (dest.transform.position - origin.transform.position);
                toDest.y = 0f;
                Vector3 rwyFwd = origin.transform.forward;
                if (Vector3.Dot(rwyFwd, toDest.normalized) < -0.15f) rwyFwd = -rwyFwd;

                Vector3 spawnPos = origin.transform.position - rwyFwd * 52f + Vector3.up * 1.9f;
                Quaternion spawnRot = Quaternion.LookRotation(rwyFwd, Vector3.up);
                aircraft.SetSpawnPoint(spawnPos, spawnRot);
            }

            // Build a wide scenic S-curve route with altitude climbs between Origin and Destination
            if (checkpoints != null && checkpoints.Count > 0 && origin != null && dest != null)
            {
                LayoutScenicCheckpoints(origin.transform.position, dest.transform.position, checkpoints);
            }

            return dest;
        }

        private static void LayoutScenicCheckpoints(Vector3 start, Vector3 end, List<Checkpoint> cps)
        {
            Vector3 dir = end - start;
            dir.y = 0f;
            float dist = Mathf.Max(600f, dir.magnitude);
            Vector3 fwd = dir.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            float baseHighY = Mathf.Max(start.y, end.y);

            // Wide curved canyon detour so every flight leg is ~2.4–4.2 km and engaging to fly!
            float swing = Mathf.Clamp(dist * 0.28f, 260f, 520f);
            Vector3 p0 = start + fwd * (dist * 0.20f);
            Vector3 p1 = Vector3.Lerp(start, end, 0.45f) - right * swing;
            Vector3 p2 = Vector3.Lerp(start, end, 0.72f) + right * (swing * 0.85f);
            Vector3 p3 = end - fwd * 300f;
            Vector3[] waypoints =
            {
                new(p0.x, start.y + 42f, p0.z),
                new(p1.x, baseHighY + 78f, p1.z),
                new(p2.x, baseHighY + 84f, p2.z),
                new(p3.x, end.y + 34f, p3.z)
            };

            for (int i = 0; i < cps.Count; i++)
            {
                if (cps[i] == null) continue;
                Vector3 wp = waypoints[Mathf.Min(i, waypoints.Length - 1)];
                // Ensure waypoint stays safely above terrain
                if (Physics.Raycast(new Vector3(wp.x, 520f, wp.z), Vector3.down, out RaycastHit hit, 600f))
                    wp.y = Mathf.Max(wp.y, hit.point.y + 28f);

                cps[i].transform.position = wp;
                Vector3 nextTarget = i + 1 < waypoints.Length ? waypoints[i + 1] : end;
                Vector3 lookDir = nextTarget - wp;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 1f)
                    cps[i].transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            }
        }
    }
}
