using System;
using UnityEngine;

namespace OpenDroneSimulator
{
    /// <summary>
    /// Main quadcopter drone controller.
    ///
    /// Wires together input → motor mixing → physics forces, implementing the
    /// physics model documented in DronePhysics.md.
    ///
    /// Setup
    /// -----
    ///   1. Attach this script to the drone root GameObject.
    ///   2. Assign a Rigidbody to the same (or child) GameObject — drag it into
    ///      the <c>droneRigidbody</c> field, or leave it null to use GetComponent.
    ///   3. Add four DroneMotor components (child GameObjects) and assign them to
    ///      motorFL, motorFR, motorBL, motorBR.  Position each child at the
    ///      physical motor location so that arm length is computed automatically.
    ///   4. Attach a DroneInputHandler component (any GameObject) and assign it
    ///      to the <c>inputHandler</c> field.
    ///
    /// Motor layout (X-configuration, top view):
    ///
    ///        Front (+Z)
    ///   [M1-FL]     [M2-FR]
    ///       \         /
    ///        ----+----
    ///       /         \
    ///   [M3-BL]     [M4-BR]
    ///        Back (−Z)
    ///
    /// Spin:  M1 CW, M2 CCW, M3 CCW, M4 CW
    ///
    /// Motor mixing (normalised [0,1] inputs T/R/P/Y):
    ///   ω1 = T − R − P − Y   (FL, CW)
    ///   ω2 = T + R − P + Y   (FR, CCW)
    ///   ω3 = T − R + P + Y   (BL, CCW)
    ///   ω4 = T + R + P − Y   (BR, CW)
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class DroneController : MonoBehaviour
    {
        // ─────────────────────────────────────────────────────────────────────
        // Inspector fields
        // ─────────────────────────────────────────────────────────────────────

        [Header("References")]
        [Tooltip("Rigidbody of the drone. Auto-fetched if null.")]
        [SerializeField] private Rigidbody droneRigidbody;

        [Tooltip("Input handler component.")]
        [SerializeField] private DroneInputHandler inputHandler;

        [Header("Motors  (X-configuration, top view)")]
        [SerializeField] private DroneMotor motorFL; // Front-Left  — CW
        [SerializeField] private DroneMotor motorFR; // Front-Right — CCW
        [SerializeField] private DroneMotor motorBL; // Back-Left   — CCW
        [SerializeField] private DroneMotor motorBR; // Back-Right  — CW

        [Header("Flight Mode")]
        [Tooltip("Stabilized mode auto-levels roll and pitch. Acro mode passes rates directly.")]
        [SerializeField] private FlightMode flightMode = FlightMode.Stabilized;

        [Header("Physics")]
        [Tooltip("Force multiplier that converts the raw thrust sum into Newtons. "
               + "Increase to make the drone feel lighter / more responsive.")]
        [SerializeField] private float thrustMultiplier = 10f;

        [Tooltip("Torque multiplier applied to roll, pitch, and yaw torques.")]
        [SerializeField] private float torqueMultiplier = 5f;

        [Tooltip("Minimum collective thrust applied even at zero throttle "
               + "(prevents free-fall physics snapping at take-off).")]
        [SerializeField] [Range(0f, 0.5f)] private float idleThrottle = 0.05f;

        [Header("Stabilized Mode — PID Gains")]
        [SerializeField] private PIDSettings rollPID  = new PIDSettings(4f, 0.5f, 0.10f);
        [SerializeField] private PIDSettings pitchPID = new PIDSettings(4f, 0.5f, 0.10f);
        [SerializeField] private PIDSettings yawPID   = new PIDSettings(2f, 0.2f, 0.05f);

        [Header("Acro Mode — Rate Limits (deg/s)")]
        [SerializeField] private float maxRollRate  = 360f;
        [SerializeField] private float maxPitchRate = 360f;
        [SerializeField] private float maxYawRate   = 180f;

        // ─────────────────────────────────────────────────────────────────────
        // Public initialization API (used by DroneBuilder)
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Assigns the four motor references programmatically.
        /// Call this before the first FixedUpdate (e.g. immediately after AddComponent).
        /// </summary>
        public void SetMotors(DroneMotor fl, DroneMotor fr, DroneMotor bl, DroneMotor br)
        {
            motorFL = fl;
            motorFR = fr;
            motorBL = bl;
            motorBR = br;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Runtime state
        // ─────────────────────────────────────────────────────────────────────

        private PIDController _rollController;
        private PIDController _pitchController;
        private PIDController _yawController;

        // Last applied motor throttle values (for debug / telemetry)
        private float _t1, _t2, _t3, _t4;

        // ─────────────────────────────────────────────────────────────────────
        // Unity lifecycle
        // ─────────────────────────────────────────────────────────────────────

        private void Awake()
        {
            if (droneRigidbody == null)
                droneRigidbody = GetComponent<Rigidbody>();

            if (inputHandler == null)
                inputHandler = GetComponentInChildren<DroneInputHandler>();

            _rollController  = new PIDController(rollPID);
            _pitchController = new PIDController(pitchPID);
            _yawController   = new PIDController(yawPID);
        }

        private void FixedUpdate()
        {
            if (inputHandler == null || droneRigidbody == null) return;

            // Read pilot inputs
            float throttle = Mathf.Max(inputHandler.Throttle, idleThrottle);
            float roll     = inputHandler.Roll;
            float pitch    = inputHandler.Pitch;
            float yaw      = inputHandler.Yaw;

            // Apply stabilization or rate control
            Vector3 angularVelocityDeg = droneRigidbody.angularVelocity * Mathf.Rad2Deg;

            if (flightMode == FlightMode.Stabilized)
            {
                // Target angles from stick deflection  (degrees)
                float targetRoll  = roll  * 45f;
                float targetPitch = pitch * 45f;

                // Unity euler angles: .z = roll (rotation around Z / forward-axis),
                //                     .x = pitch (rotation around X / right-axis).
                float currentRoll  = transform.eulerAngles.z;
                float currentPitch = transform.eulerAngles.x;

                // Unwrap euler angles to [−180, 180]
                currentRoll  = WrapAngle(currentRoll);
                currentPitch = WrapAngle(currentPitch);

                roll  = _rollController.Update(targetRoll,  currentRoll,  Time.fixedDeltaTime);
                pitch = _pitchController.Update(targetPitch, currentPitch, Time.fixedDeltaTime);

                // Yaw: rate control even in stabilized mode (like a real FC)
                float targetYawRate = yaw * maxYawRate;
                yaw = _yawController.Update(targetYawRate, angularVelocityDeg.y, Time.fixedDeltaTime);
            }
            else // Acro
            {
                // Map stick to rate setpoint, then apply torque proportional to error
                float targetRollRate  = roll  * maxRollRate;
                float targetPitchRate = pitch * maxPitchRate;
                float targetYawRate   = yaw   * maxYawRate;

                // Body-frame axes: X = right (roll), Z = forward (pitch), Y = up (yaw).
                // angularVelocity is in world space but at small angles equals body-space rate.
                roll  = _rollController.Update(targetRollRate,  angularVelocityDeg.x, Time.fixedDeltaTime);
                pitch = _pitchController.Update(targetPitchRate, angularVelocityDeg.z, Time.fixedDeltaTime);
                yaw   = _yawController.Update(targetYawRate,   angularVelocityDeg.y, Time.fixedDeltaTime);
            }

            // Clamp PID outputs to [−1, +1]
            roll  = Mathf.Clamp(roll,  -1f, 1f);
            pitch = Mathf.Clamp(pitch, -1f, 1f);
            yaw   = Mathf.Clamp(yaw,   -1f, 1f);

            // Motor mixing
            _t1 = Mathf.Clamp01(throttle - roll - pitch - yaw); // FL  CW
            _t2 = Mathf.Clamp01(throttle + roll - pitch + yaw); // FR  CCW
            _t3 = Mathf.Clamp01(throttle - roll + pitch + yaw); // BL  CCW
            _t4 = Mathf.Clamp01(throttle + roll + pitch - yaw); // BR  CW

            // Update motors
            if (motorFL != null) motorFL.SetThrottle(_t1);
            if (motorFR != null) motorFR.SetThrottle(_t2);
            if (motorBL != null) motorBL.SetThrottle(_t3);
            if (motorBR != null) motorBR.SetThrottle(_t4);

            // Compute total thrust and torques
            float totalThrust = SumThrust();
            Vector3 torque    = ComputeTorque();

            // Apply forces in body-local space
            droneRigidbody.AddRelativeForce(Vector3.up * totalThrust * thrustMultiplier, ForceMode.Force);
            droneRigidbody.AddRelativeTorque(torque * torqueMultiplier, ForceMode.Force);
        }

        // ─────────────────────────────────────────────────────────────────────
        // Physics helpers
        // ─────────────────────────────────────────────────────────────────────

        private float SumThrust()
        {
            float t = 0f;
            if (motorFL != null) t += motorFL.Thrust;
            if (motorFR != null) t += motorFR.Thrust;
            if (motorBL != null) t += motorBL.Thrust;
            if (motorBR != null) t += motorBR.Thrust;
            return t;
        }

        private Vector3 ComputeTorque()
        {
            float armLength = CalculateArmLength();

            // Thrust values
            float f1 = motorFL != null ? motorFL.Thrust : 0f;
            float f2 = motorFR != null ? motorFR.Thrust : 0f;
            float f3 = motorBL != null ? motorBL.Thrust : 0f;
            float f4 = motorBR != null ? motorBR.Thrust : 0f;

            // Roll torque  (positive = roll right, i.e. +X in body frame)
            float rollTorque  = armLength * ((f2 + f4) - (f1 + f3));

            // Pitch torque (positive = pitch forward, i.e. +Z in body frame)
            float pitchTorque = armLength * ((f3 + f4) - (f1 + f2));

            // Yaw torque from reaction torques (CCW motors positive)
            float yawTorque = 0f;
            if (motorFL != null) yawTorque += motorFL.ReactionTorque;
            if (motorFR != null) yawTorque += motorFR.ReactionTorque;
            if (motorBL != null) yawTorque += motorBL.ReactionTorque;
            if (motorBR != null) yawTorque += motorBR.ReactionTorque;

            return new Vector3(rollTorque, yawTorque, pitchTorque);
        }

        /// <summary>
        /// Derives arm length from the motor positions in local space.
        /// Falls back to 0.2 m if no motors are assigned.
        /// </summary>
        private float CalculateArmLength()
        {
            if (motorFL != null)
                return motorFL.transform.localPosition.magnitude;
            if (motorFR != null)
                return motorFR.transform.localPosition.magnitude;
            return 0.2f;
        }

        private static float WrapAngle(float angle)
        {
            angle %= 360f;
            if (angle > 180f)  return angle - 360f;
            if (angle < -180f) return angle + 360f;
            return angle;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Diagnostics (visible in Inspector at runtime)
        // ─────────────────────────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            // Draw thrust vectors for each motor when selected in the Editor
            DrawMotorGizmo(motorFL, Color.red);
            DrawMotorGizmo(motorFR, Color.green);
            DrawMotorGizmo(motorBL, Color.blue);
            DrawMotorGizmo(motorBR, Color.yellow);
        }

        private static void DrawMotorGizmo(DroneMotor motor, Color color)
        {
            if (motor == null) return;
            Gizmos.color = color;
            Vector3 pos = motor.transform.position;
            Gizmos.DrawSphere(pos, 0.02f);
            Gizmos.DrawLine(pos, pos + motor.transform.up * (motor.Thrust * 10f));
        }
#endif

        // ─────────────────────────────────────────────────────────────────────
        // Nested types
        // ─────────────────────────────────────────────────────────────────────

        public enum FlightMode
        {
            /// <summary>Automatically levels roll and pitch when sticks are centred.</summary>
            Stabilized,
            /// <summary>Stick controls rotation rate directly (freestyle / racing).</summary>
            Acro
        }

        /// <summary>PID gain settings (serialisable data container).</summary>
        [Serializable]
        public class PIDSettings
        {
            public float Kp;
            public float Ki;
            public float Kd;

            public PIDSettings(float kp, float ki, float kd)
            {
                Kp = kp; Ki = ki; Kd = kd;
            }
        }

        /// <summary>Discrete-time PID controller with integral anti-windup.</summary>
        private class PIDController
        {
            private readonly PIDSettings _settings;
            private float _integral;
            private float _previousError;

            private const float IntegralClamp = 1f;

            public PIDController(PIDSettings settings)
            {
                _settings = settings;
            }

            public float Update(float setpoint, float measured, float dt)
            {
                float error = setpoint - measured;
                _integral = Mathf.Clamp(_integral + error * dt, -IntegralClamp, IntegralClamp);
                float derivative = dt > 0f ? (error - _previousError) / dt : 0f;
                _previousError = error;
                return _settings.Kp * error
                     + _settings.Ki * _integral
                     + _settings.Kd * derivative;
            }

            public void Reset()
            {
                _integral      = 0f;
                _previousError = 0f;
            }
        }
    }
}
