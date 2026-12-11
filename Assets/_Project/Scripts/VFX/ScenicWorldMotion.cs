using UnityEngine;

namespace BushPilot.VFX
{
    /// <summary>
    /// Adds subtle, zero-allocation ambient motion to scenic landmarks (floating hot air balloons,
    /// rocking boats on the lake, or slowly spinning wind turbines) so the alpine world feels alive.
    /// </summary>
    public class ScenicWorldMotion : MonoBehaviour
    {
        public float bobAmplitude = 2.4f;
        public float bobSpeed = 0.45f;
        public float yawSpinSpeed = 6f;
        public float phaseOffset;

        private Vector3 _originPos;

        private void Start()
        {
            _originPos = transform.position;
            if (Mathf.Approximately(phaseOffset, 0f))
                phaseOffset = (_originPos.x + _originPos.z) * 0.02f;
        }

        private void Update()
        {
            float t = Time.time * bobSpeed + phaseOffset;
            transform.position = _originPos + Vector3.up * (Mathf.Sin(t) * bobAmplitude);
            if (Mathf.Abs(yawSpinSpeed) > 0.01f)
                transform.Rotate(Vector3.up, yawSpinSpeed * Time.deltaTime, Space.World);
        }
    }
}
