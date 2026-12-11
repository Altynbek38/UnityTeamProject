using UnityEngine;

namespace BushPilot.Cargo
{
    /// <summary>
    /// Physical 3D supply crate dropped from the aircraft.
    /// Ignores collision with the parent aircraft, deploys a visible parachute with suspension cords
    /// and a smoke trail, and evaluates landing accuracy against CargoDropZone.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class CargoCrate : MonoBehaviour
    {
        private Rigidbody _rb;
        private GameObject _parachuteCanopy;
        private CargoDropZone _targetZone;
        private CargoBay _cargoBay;
        private float _airTime;
        private bool _chuteDeployed;
        private bool _hasLanded;

        public void Launch(Vector3 initialVelocity, Collider[] ignoreColliders, CargoDropZone targetZone, CargoBay cargoBay)
        {
            _targetZone = targetZone;
            _cargoBay = cargoBay;

            Collider myCol = GetComponent<Collider>();
            if (myCol != null && ignoreColliders != null)
            {
                foreach (Collider c in ignoreColliders)
                {
                    if (c != null) Physics.IgnoreCollision(myCol, c, true);
                }
            }

            _rb = GetComponent<Rigidbody>();
            _rb.mass = 2.5f;
            _rb.linearDamping = 0.2f;
            _rb.angularDamping = 3.5f;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            // Inherit forward motion so the chute stays clearly visible below/behind the aircraft in Chase Cam
            _rb.linearVelocity = initialVelocity * 0.85f + Vector3.down * 4.5f;

            BuildCrateAndParachuteVisuals();
        }

        private void Update()
        {
            if (_hasLanded) return;

            _airTime += Time.deltaTime;
            if (!_chuteDeployed && _airTime >= 0.15f)
            {
                DeployParachute();
            }

            if (_chuteDeployed)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.identity, 5f * Time.deltaTime);
            }
        }

        private void DeployParachute()
        {
            _chuteDeployed = true;
            if (_rb != null) _rb.linearDamping = 1.85f;
            if (_parachuteCanopy != null) _parachuteCanopy.SetActive(true);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_hasLanded) return;
            if (collision.collider.GetComponentInParent<BushPilot.Flight.AircraftController>() != null) return;

            _hasLanded = true;
            if (_parachuteCanopy != null) _parachuteCanopy.SetActive(false);

            if (_targetZone != null && _cargoBay != null)
            {
                _targetZone.EvaluateCrateLanding(transform.position, out float dist, out string grade);
                _cargoBay.RecordAirdropResult(dist, grade);
            }
        }

        private void BuildCrateAndParachuteVisuals()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            // Large high-visibility supply crate
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "CrateMesh";
            box.transform.SetParent(transform, false);
            box.transform.localScale = new Vector3(1.5f, 1.2f, 1.5f);
            Destroy(box.GetComponent<Collider>());
            Material crateMat = new Material(lit) { color = new Color(0.78f, 0.50f, 0.16f) };
            if (crateMat.HasProperty("_BaseColor")) crateMat.SetColor("_BaseColor", crateMat.color);
            box.GetComponent<Renderer>().sharedMaterial = crateMat;

            // Parachute canopy + 4 suspension lines
            _parachuteCanopy = new GameObject("ParachuteCanopy");
            _parachuteCanopy.transform.SetParent(transform, false);
            _parachuteCanopy.transform.localPosition = new Vector3(0f, 4.2f, 0f);

            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.transform.SetParent(_parachuteCanopy.transform, false);
            dome.transform.localScale = new Vector3(5.6f, 2.2f, 5.6f);
            Destroy(dome.GetComponent<Collider>());
            Material chuteMat = new Material(unlit) { color = new Color(1f, 0.42f, 0.08f) };
            if (chuteMat.HasProperty("_BaseColor")) chuteMat.SetColor("_BaseColor", chuteMat.color);
            dome.GetComponent<Renderer>().sharedMaterial = chuteMat;

            Material cordMat = new Material(unlit) { color = Color.white };
            Vector3[] offsets = { new(-0.9f, -2f, -0.9f), new(0.9f, -2f, -0.9f), new(-0.9f, -2f, 0.9f), new(0.9f, -2f, 0.9f) };
            foreach (Vector3 off in offsets)
            {
                GameObject cord = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cord.transform.SetParent(_parachuteCanopy.transform, false);
                cord.transform.localPosition = off;
                cord.transform.localScale = new Vector3(0.06f, 2.0f, 0.06f);
                cord.transform.up = (new Vector3(off.x * 2.2f, 0f, off.z * 2.2f) - new Vector3(0f, -4f, 0f)).normalized;
                Destroy(cord.GetComponent<Collider>());
                cord.GetComponent<Renderer>().sharedMaterial = cordMat;
            }

            // Orange trail behind the falling crate so it's unmistakable from the cockpit/chase cam
            TrailRenderer tr = gameObject.AddComponent<TrailRenderer>();
            tr.time = 3.5f;
            tr.startWidth = 0.5f;
            tr.endWidth = 0.05f;
            tr.material = new Material(Shader.Find("Sprites/Default") ?? unlit);
            tr.startColor = new Color(1f, 0.55f, 0.1f, 0.75f);
            tr.endColor = new Color(1f, 0.55f, 0.1f, 0f);

            _parachuteCanopy.SetActive(false);
        }
    }
}
