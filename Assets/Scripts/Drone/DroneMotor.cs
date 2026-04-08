using UnityEngine;

namespace OpenDroneSimulator
{
    /// <summary>
    /// Simulates a single quadcopter motor.
    /// Computes thrust force and reaction torque from a normalised throttle command
    /// according to the physics model described in DronePhysics.md.
    ///
    ///   Thrust:          F = thrustCoefficient * omega^2
    ///   Reaction torque: M = torqueCoefficient * omega^2
    ///
    /// where omega (rad/s) is linearly mapped from the [0, 1] throttle input.
    /// </summary>
    public class DroneMotor : MonoBehaviour
    {
        // ── Inspector parameters ─────────────────────────────────────────────

        [Tooltip("Maximum angular velocity of the motor in rad/s (≈ max RPM * 2π / 60).")]
        [SerializeField] private float maxAngularVelocity = 1047f; // ~10 000 RPM

        [Tooltip("Thrust coefficient k_T  (N·s²/rad²). F = k_T * ω².")]
        [SerializeField] private float thrustCoefficient = 3e-5f;

        [Tooltip("Torque coefficient k_Q  (N·m·s²/rad²). M = k_Q * ω².")]
        [SerializeField] private float torqueCoefficient = 7.5e-7f;

        [Tooltip("+1 = spins counter-clockwise (CCW), -1 = clockwise (CW). "
               + "Determines the sign of the reaction torque around the yaw axis.")]
        [SerializeField] private int spinDirection = 1; // +1 CCW, -1 CW

        // ── Runtime state ─────────────────────────────────────────────────────

        /// <summary>Current normalised throttle command in the range [0, 1].</summary>
        public float Throttle { get; private set; }

        /// <summary>Current angular velocity (rad/s) derived from throttle.</summary>
        public float AngularVelocity { get; private set; }

        /// <summary>Thrust force (N) produced this frame.</summary>
        public float Thrust { get; private set; }

        /// <summary>Reaction torque (N·m) produced this frame (signed by spin direction).</summary>
        public float ReactionTorque { get; private set; }

        // ── Public API ────────────────────────────────────────────────────────

        /// <summary>
        /// Sets the spin direction programmatically.
        /// Use +1 for CCW (positive reaction torque) and -1 for CW.
        /// Call this before the motor is first updated (e.g. from DroneBuilder).
        /// </summary>
        public void SetSpinDirection(int direction)
        {
            spinDirection = (direction >= 0) ? 1 : -1;
        }

        /// <summary>
        /// Updates the motor state for the given normalised throttle command.
        /// Call this from the drone controller before reading Thrust / ReactionTorque.
        /// </summary>
        /// <param name="throttle">Normalised throttle in [0, 1].</param>
        public void SetThrottle(float throttle)
        {
            Throttle = Mathf.Clamp01(throttle);
            AngularVelocity = Throttle * maxAngularVelocity;
            float omegaSquared = AngularVelocity * AngularVelocity;
            Thrust = thrustCoefficient * omegaSquared;
            ReactionTorque = spinDirection * torqueCoefficient * omegaSquared;
        }
    }
}
