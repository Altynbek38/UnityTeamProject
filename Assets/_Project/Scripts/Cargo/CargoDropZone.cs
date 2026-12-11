using UnityEngine;

namespace BushPilot.Cargo
{
    /// <summary>
    /// Ground target zone for parachute cargo airdrops, marked with a high-visibility
    /// orange pad, vertical sky beacon, and URP-compatible rising signal smoke.
    /// </summary>
    public class CargoDropZone : MonoBehaviour
    {
        [SerializeField] private string _campName = "Mountain Outpost Camp";
        [SerializeField] private float _bullseyeRadius = 25f;
        [SerializeField] private float _acceptableRadius = 65f;

        public string CampName => _campName;
        public float AcceptableRadius => _acceptableRadius;

        private bool _visualsBuilt;

        private void Start()
        {
            if (!_visualsBuilt) BuildSignalVisuals();
        }

        public void EvaluateCrateLanding(Vector3 landingPosition, out float distanceMeters, out string gradeLabel)
        {
            Vector2 delta = new Vector2(landingPosition.x - transform.position.x, landingPosition.z - transform.position.z);
            distanceMeters = delta.magnitude;

            if (distanceMeters <= _bullseyeRadius) gradeLabel = "BULLSEYE!";
            else if (distanceMeters <= _acceptableRadius) gradeLabel = "ON TARGET";
            else gradeLabel = "OFF TARGET";
        }

        public static CargoDropZone EnsureDropZoneInScene(Vector3 fallbackPosition)
        {
            CargoDropZone existing = FindFirstObjectByType<CargoDropZone>();
            if (existing != null) return existing;

            Vector3 groundedPos = fallbackPosition;
            if (Physics.Raycast(fallbackPosition + Vector3.up * 250f, Vector3.down, out RaycastHit hit, 500f))
                groundedPos.y = hit.point.y + 0.15f;
            else
                groundedPos.y = 0.15f;

            GameObject go = new GameObject("Camp_AirdropZone");
            go.transform.position = groundedPos;
            CargoDropZone dz = go.AddComponent<CargoDropZone>();
            dz.BuildSignalVisuals();
            return dz;
        }

        private void BuildSignalVisuals()
        {
            if (_visualsBuilt) return;
            _visualsBuilt = true;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material orangeMat = CreateUnlitMat(unlit, new Color(1f, 0.42f, 0.05f, 0.92f));
            Material whiteMat = CreateUnlitMat(unlit, Color.white);

            // Outer orange target pad + inner bullseye pad
            CreateCylinder("DropTargetRing", new Vector3(0f, 0.2f, 0f), new Vector3(44f, 0.2f, 44f), orangeMat);
            CreateCylinder("DropTargetBullseye", new Vector3(0f, 0.35f, 0f), new Vector3(16f, 0.2f, 16f), whiteMat);

            // Tall glowing orange sky marker pillar so pilot spots the camp from 1+ km away
            Material beamMat = CreateUnlitMat(Shader.Find("Sprites/Default") ?? unlit, new Color(1f, 0.48f, 0.08f, 0.35f));
            CreateCylinder("DropSkyBeacon", new Vector3(0f, 65f, 0f), new Vector3(4.5f, 65f, 4.5f), beamMat);

            BuildCampProps();

            // URP-safe rising orange signal smoke plume
            GameObject smokeObj = new GameObject("SignalSmoke_VFX");
            smokeObj.transform.SetParent(transform, false);
            smokeObj.transform.localPosition = new Vector3(0f, 1.5f, 0f);

            ParticleSystem ps = smokeObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 6.5f;
            main.startSpeed = 8.5f;
            main.startSize = new ParticleSystem.MinMaxCurve(4.5f, 11f);
            main.startColor = new Color(1f, 0.46f, 0.1f, 0.55f);
            main.maxParticles = 90;

            var emission = ps.emission;
            emission.rateOverTime = 12f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 2.5f;

            ParticleSystemRenderer psr = smokeObj.GetComponent<ParticleSystemRenderer>();
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (pShader != null) psr.material = new Material(pShader);
        }

        private void BuildCampProps()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material tentMat = CreateUnlitMat(lit, new Color(0.88f, 0.52f, 0.14f));
            Material roofMat = CreateUnlitMat(lit, new Color(0.24f, 0.36f, 0.26f));
            Material woodMat = CreateUnlitMat(lit, new Color(0.55f, 0.36f, 0.18f));

            // Two mountain expedition tents & stacked supply crates beside the drop pad
            CreateBox("CampTent_A", new Vector3(26f, 2.2f, 10f), new Vector3(9f, 4.4f, 6f), new Vector3(0f, -20f, 0f), tentMat);
            CreateBox("CampTent_B", new Vector3(24f, 2.0f, -12f), new Vector3(7f, 4.0f, 5.5f), new Vector3(0f, 18f, 0f), roofMat);
            CreateBox("CampCrates", new Vector3(19f, 1.1f, 0f), new Vector3(3.2f, 2.2f, 3.2f), Vector3.zero, woodMat);
        }

        private void CreateBox(string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(transform, false);
            obj.transform.localPosition = pos;
            obj.transform.localScale = scale;
            obj.transform.localRotation = Quaternion.Euler(euler);
            obj.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void CreateCylinder(string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            obj.name = name;
            obj.transform.SetParent(transform, false);
            obj.transform.localPosition = pos;
            obj.transform.localScale = scale;
            Destroy(obj.GetComponent<Collider>());
            obj.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Material CreateUnlitMat(Shader shader, Color color)
        {
            Material mat = new Material(shader) { color = color };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            return mat;
        }
    }
}
