using System;
using UnityEngine;

namespace BushPilot.Flight
{
    /// <summary>
    /// Holds resolved pivot transforms for all animated aircraft control surfaces.
    /// </summary>
    public struct ControlSurfaceRig
    {
        public Transform Propeller;
        public Transform LeftAileron;
        public Transform RightAileron;
        public Transform LeftFlap;
        public Transform RightFlap;
        public Transform LeftElevator;
        public Transform RightElevator;
        public Transform Rudder;
        public Transform LeftYoke;
        public Transform RightYoke;
    }

    /// <summary>
    /// Prepares the imported Cessna 172 FBX hierarchy at startup: disables imported Animators,
    /// auto-discovers flaps/tail/yokes, mirrors the damaged right flap mesh, and wraps clean hinge pivots.
    /// </summary>
    public static class CessnaRigSetup
    {
        private const float RudderSweepAngleDeg = -21.6f;

        public static ControlSurfaceRig BuildRig(Transform aircraftRoot, Transform visualRoot, ControlSurfaceRig rig)
        {
            DisableImportedAnimators(aircraftRoot);
            if (visualRoot != null)
            {
                AutoDetectMissingParts(aircraftRoot, visualRoot, ref rig);
            }

            rig.Propeller = WrapPivot(aircraftRoot, rig.Propeller, "Propeller_AutoPivot", false, false);
            rig.LeftAileron = WrapPivot(aircraftRoot, rig.LeftAileron, "LeftAileron_AutoPivot", true, false);
            rig.RightAileron = WrapPivot(aircraftRoot, rig.RightAileron, "RightAileron_AutoPivot", true, false);
            rig.LeftFlap = WrapPivot(aircraftRoot, rig.LeftFlap, "LeftFlap_AutoPivot", true, false);
            rig.RightFlap = WrapPivot(aircraftRoot, rig.RightFlap, "RightFlap_AutoPivot", true, false);
            rig.LeftElevator = WrapPivot(aircraftRoot, rig.LeftElevator, "Elevator_AutoPivot", true, false);
            rig.RightElevator = WrapPivot(aircraftRoot, rig.RightElevator, "RightElevator_AutoPivot", true, false);
            rig.Rudder = WrapPivot(aircraftRoot, rig.Rudder, "Rudder_AutoPivot", true, true);
            rig.LeftYoke = WrapPivot(aircraftRoot, rig.LeftYoke, "LeftYoke_AutoPivot", false, false);
            rig.RightYoke = WrapPivot(aircraftRoot, rig.RightYoke, "RightYoke_AutoPivot", false, false);
            return rig;
        }

        private static void DisableImportedAnimators(Transform root)
        {
            foreach (Animator anim in root.GetComponentsInChildren<Animator>(true)) anim.enabled = false;
            foreach (Animation legacy in root.GetComponentsInChildren<Animation>(true)) legacy.enabled = false;
        }

        private static void AutoDetectMissingParts(Transform root, Transform visualRoot, ref ControlSurfaceRig rig)
        {
            Renderer[] renderers = visualRoot.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            GetWingReference(root, rig.LeftAileron, rig.RightAileron, out float leftX, out float rightX, out float wingY, out float wingZ);

            Transform bestLeftFlap = null, bestRightFlap = null, bestRudder = null;
            Transform bestLeftElev = null, bestRightElev = null;
            float leftScore = float.MaxValue, rightScore = float.MaxValue;
            float rudderZ = float.MaxValue, leftElevZ = float.MaxValue, rightElevZ = float.MaxValue;

            foreach (Renderer r in renderers)
            {
                if (r.transform == rig.LeftAileron || r.transform == rig.RightAileron || r.transform == rig.Propeller)
                    continue;

                string name = r.gameObject.name;
                if (name.IndexOf("Steering", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (rig.LeftYoke == null) rig.LeftYoke = r.transform;
                    else if (rig.RightYoke == null && r.transform != rig.LeftYoke) rig.RightYoke = r.transform;
                    continue;
                }
                if (name.IndexOf("Interior", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                Bounds b = r.bounds;
                float maxDim = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (maxDim > 3.5f || maxDim < 0.35f) continue;

                Vector3 c = root.InverseTransformPoint(b.center);

                // Inner wing flaps
                if (b.size.y < 0.75f && Mathf.Abs(c.y - wingY) < 0.7f && Mathf.Abs(c.z - wingZ) < 1.2f)
                {
                    float dist = Mathf.Abs(c.z - wingZ) + Mathf.Abs(c.y - wingY);
                    if (c.x < -0.6f && c.x > leftX + 0.5f && dist < leftScore) { leftScore = dist; bestLeftFlap = r.transform; }
                    else if (c.x > 0.6f && c.x < rightX - 0.5f && dist < rightScore) { rightScore = dist; bestRightFlap = r.transform; }
                }

                // Tail rudder and split elevators (rearmost parts behind Z = -2.2m)
                if (c.z < -2.2f)
                {
                    if (b.size.y > b.size.x * 1.35f && Mathf.Abs(c.x) < 0.65f && c.z < rudderZ)
                    {
                        rudderZ = c.z; bestRudder = r.transform;
                    }
                    else if (b.size.x > b.size.y * 1.4f && b.size.y < 0.65f && b.size.z < 0.85f)
                    {
                        if (c.x <= 0.2f && c.z < leftElevZ) { leftElevZ = c.z; bestLeftElev = r.transform; }
                        else if (c.x > 0.2f && c.z < rightElevZ) { rightElevZ = c.z; bestRightElev = r.transform; }
                    }
                }
            }

            if (rig.LeftFlap == null) rig.LeftFlap = bestLeftFlap;
            if (rig.RightFlap == null) rig.RightFlap = bestRightFlap;
            if (rig.LeftFlap != null && IsRightFlapBroken(rig.LeftFlap, rig.RightFlap))
            {
                DisableRenderers(rig.RightFlap, rig.LeftFlap);
                rig.RightFlap = CreateMirroredFlap(root, rig.LeftFlap);
            }

            if (rig.Rudder == null) rig.Rudder = bestRudder;
            if (rig.LeftElevator == null) rig.LeftElevator = bestLeftElev;
            if (rig.RightElevator == null && bestRightElev != rig.LeftElevator) rig.RightElevator = bestRightElev;
        }

        private static void GetWingReference(Transform root, Transform leftAil, Transform rightAil, out float leftX, out float rightX, out float wingY, out float wingZ)
        {
            leftX = -3.8f; rightX = 3.8f; wingY = 0.5f; wingZ = 0f;
            if (leftAil != null && leftAil.GetComponentInChildren<Renderer>() is Renderer lr)
            {
                Vector3 c = root.InverseTransformPoint(lr.bounds.center);
                leftX = c.x; wingY = c.y; wingZ = c.z;
            }
            if (rightAil != null && rightAil.GetComponentInChildren<Renderer>() is Renderer rr)
                rightX = root.InverseTransformPoint(rr.bounds.center).x;
        }

        private static bool IsRightFlapBroken(Transform leftFlap, Transform rightFlap)
        {
            if (rightFlap == null || rightFlap == leftFlap) return true;
            if (rightFlap.name.IndexOf("0.017", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            MeshFilter lm = leftFlap.GetComponentInChildren<MeshFilter>();
            MeshFilter rm = rightFlap.GetComponentInChildren<MeshFilter>();
            if (rm == null || rm.sharedMesh == null || rm.sharedMesh.vertexCount < 8) return true;
            return lm != null && lm.sharedMesh != null && rm.sharedMesh.vertexCount < lm.sharedMesh.vertexCount * 0.75f;
        }

        private static void DisableRenderers(Transform target, Transform protect)
        {
            if (target == null || target == protect) return;
            foreach (Renderer r in target.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        private static Transform CreateMirroredFlap(Transform root, Transform leftFlap)
        {
            Renderer leftR = leftFlap.GetComponentInChildren<Renderer>();
            if (leftR == null) return null;

            GameObject clone = UnityEngine.Object.Instantiate(leftFlap.gameObject, leftFlap.parent, false);
            clone.name = "RightFlap_Mirrored";
            Vector3 lp = leftFlap.localPosition;
            clone.transform.localPosition = new Vector3(-lp.x, lp.y, lp.z);
            clone.transform.localRotation = leftFlap.localRotation;
            Vector3 ls = leftFlap.localScale;
            clone.transform.localScale = new Vector3(-Mathf.Abs(ls.x), ls.y, ls.z);

            Renderer cloneR = clone.GetComponentInChildren<Renderer>();
            if (cloneR == null) { UnityEngine.Object.Destroy(clone); return null; }
            cloneR.enabled = true;

            Vector3 lc = root.InverseTransformPoint(leftR.bounds.center);
            Vector3 targetWorld = root.TransformPoint(new Vector3(-lc.x, lc.y, lc.z));
            Vector3 shift = targetWorld - cloneR.bounds.center;
            if (shift.sqrMagnitude > 0.0001f) clone.transform.position += shift;
            return clone.transform;
        }

        private static Transform WrapPivot(Transform root, Transform part, string pivotName, bool hingeAtFront, bool isRudder)
        {
            if (part == null) return null;
            Renderer r = part.GetComponentInChildren<Renderer>();
            if (r == null) return part;

            Bounds b = r.bounds;
            GameObject pivot = new GameObject(pivotName);
            pivot.transform.SetParent(part.parent, true);

            Vector3 hingePos = b.center;
            if (hingeAtFront)
                hingePos += root.forward * (b.extents.z * (isRudder ? 0.45f : 0.68f));

            pivot.transform.position = hingePos;
            pivot.transform.rotation = isRudder
                ? root.rotation * Quaternion.Euler(RudderSweepAngleDeg, 0f, 0f)
                : root.rotation;

            part.SetParent(pivot.transform, true);
            return pivot.transform;
        }
    }
}
