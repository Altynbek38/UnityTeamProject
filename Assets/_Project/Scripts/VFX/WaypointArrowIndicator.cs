using BushPilot.Missions;
using UnityEngine;

namespace BushPilot.VFX
{
    /// <summary>
    /// Floating 3D chevron compass arrow hovering above the aircraft and pointing
    /// smoothly toward the currently active waypoint, drop zone, or destination runway.
    /// </summary>
    public class WaypointArrowIndicator : MonoBehaviour
    {
        private Transform _aircraft;
        private MissionManager _missionManager;
        private Transform _arrowRoot;

        public void Initialize(Transform aircraft, MissionManager missionManager)
        {
            _aircraft = aircraft;
            _missionManager = missionManager;
            BuildArrowMesh();
        }

        private void OnDestroy()
        {
            if (_arrowRoot != null) Destroy(_arrowRoot.gameObject);
        }

        private void Update()
        {
            if (_arrowRoot == null || _aircraft == null || _missionManager == null) return;

            Transform target = _missionManager.ActiveTargetTransform;
            bool shouldShow = target != null
                              && _missionManager.CurrentState != MissionState.Success
                              && _missionManager.CurrentState != MissionState.Failed;

            if (_arrowRoot.gameObject.activeSelf != shouldShow)
                _arrowRoot.gameObject.SetActive(shouldShow);

            if (!shouldShow) return;

            _arrowRoot.position = _aircraft.position + Vector3.up * 2.85f;
            Vector3 dir = target.position - _arrowRoot.position;
            if (dir.sqrMagnitude > 1f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                _arrowRoot.rotation = Quaternion.Slerp(_arrowRoot.rotation, targetRot, 14f * Time.deltaTime);
            }
        }

        private void BuildArrowMesh()
        {
            GameObject root = new GameObject("Waypoint3DCompassArrow");
            _arrowRoot = root.transform;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material mat = new Material(shader);
            Color gold = new Color(1f, 0.78f, 0.12f, 0.9f);
            mat.color = gold;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", gold);

            CreateBar("ArrowShaft", new Vector3(0f, 0f, -0.25f), Vector3.zero, new Vector3(0.22f, 0.08f, 0.85f), mat);
            CreateBar("ArrowHead_L", new Vector3(-0.22f, 0f, 0.22f), new Vector3(0f, -38f, 0f), new Vector3(0.18f, 0.09f, 0.72f), mat);
            CreateBar("ArrowHead_R", new Vector3(0.22f, 0f, 0.22f), new Vector3(0f, 38f, 0f), new Vector3(0.18f, 0.09f, 0.72f), mat);
        }

        private void CreateBar(string name, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(_arrowRoot, false);
            part.transform.localPosition = pos;
            part.transform.localRotation = Quaternion.Euler(euler);
            part.transform.localScale = scale;
            Destroy(part.GetComponent<Collider>());
            part.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
