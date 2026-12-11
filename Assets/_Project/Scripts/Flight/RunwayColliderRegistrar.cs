using System;
using UnityEngine;

namespace BushPilot.Flight
{
    /// <summary>
    /// Ensures any imported 3D runway meshes (e.g. 'runway1') in the scene
    /// have a MeshCollider and a LandingZone marker attached at startup.
    /// </summary>
    public static class RunwayColliderRegistrar
    {
        public static void RegisterSceneRunways()
        {
            foreach (GameObject go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            {
                if (go.name.IndexOf("runway", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (go.GetComponentInParent<LandingZone>() != null) continue;

                if (go.GetComponentInChildren<Collider>() == null)
                {
                    MeshFilter mf = go.GetComponentInChildren<MeshFilter>();
                    if (mf != null) mf.gameObject.AddComponent<MeshCollider>();
                }

                LandingZone zone = go.AddComponent<LandingZone>();
                zone.runwayName = go.name;
                zone.isDestinationRunway = go.transform.position.z > 400f;
            }
        }

        public static LandingZone ResolveFromCollider(Collider col)
        {
            if (col == null) return null;

            LandingZone zone = col.GetComponentInParent<LandingZone>();
            if (zone != null) return zone;

            if (col.gameObject.name.IndexOf("runway", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                foreach (LandingZone lz in UnityEngine.Object.FindObjectsByType<LandingZone>(FindObjectsSortMode.None))
                {
                    if (lz.isDestinationRunway) return lz;
                }
            }
            return null;
        }
    }
}
