using UnityEngine;

namespace BushPilot.Flight
{
    /// <summary>
    /// Computes real-time aircraft flight telemetry: airspeed, altitude, pitch/roll,
    /// angle of attack, ground contact, and aerodynamic stall state.
    /// </summary>
    public class AircraftTelemetry : MonoBehaviour
    {
        public float ForwardSpeed { get; private set; }
        public float SpeedKmh => ForwardSpeed * 3.6f;
        public float VerticalSpeed { get; private set; }
        public float Altitude { get; private set; }
        public float CurrentRollAngle { get; private set; }
        public float CurrentPitchAngle { get; private set; }
        public float AngleOfAttack { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool IsStalling { get; private set; }

        public void Sample(Rigidbody rb, AircraftStats stats, int flapStage, float groundCheckDistance, LayerMask groundLayers)
        {
            if (rb == null) return;

            Vector3 velocity = rb.linearVelocity;
            ForwardSpeed = Mathf.Max(0f, Vector3.Dot(velocity, transform.forward));
            VerticalSpeed = velocity.y;
            Altitude = transform.position.y;

            Vector3 euler = transform.eulerAngles;
            CurrentPitchAngle = NormalizeAngle(euler.x);
            CurrentRollAngle = NormalizeAngle(euler.z);

            AngleOfAttack = ComputeAngleOfAttack(velocity);
            IsGrounded = CheckGroundContact(rb, groundCheckDistance, groundLayers);

            if (stats != null)
            {
                float effectiveStallSpeed = stats.stallSpeed - flapStage * 1.4f;
                bool noseTooHigh = -CurrentPitchAngle > stats.criticalStallPitchAngle
                                   || AngleOfAttack > stats.criticalStallPitchAngle;
                IsStalling = !IsGrounded && Altitude > 4f
                             && (ForwardSpeed < effectiveStallSpeed
                                 || (ForwardSpeed < stats.takeoffSpeed * 1.15f && noseTooHigh));
            }
        }

        public void ClearStall()
        {
            IsStalling = false;
        }

        private float ComputeAngleOfAttack(Vector3 velocity)
        {
            if (velocity.sqrMagnitude <= 1.5f) return 0f;
            Vector3 localVel = transform.InverseTransformDirection(velocity.normalized);
            return -Mathf.Atan2(localVel.y, Mathf.Max(0.01f, localVel.z)) * Mathf.Rad2Deg;
        }

        private bool CheckGroundContact(Rigidbody rb, float distance, LayerMask layers)
        {
            return Physics.Raycast(
                transform.position + Vector3.up * 0.4f,
                Vector3.down,
                out RaycastHit hit,
                distance + 0.4f,
                layers,
                QueryTriggerInteraction.Ignore) && hit.rigidbody != rb;
        }

        private static float NormalizeAngle(float angle)
        {
            angle %= 360f;
            if (angle > 180f) angle -= 360f;
            return angle;
        }
    }
}
