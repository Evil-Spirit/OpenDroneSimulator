using UnityEngine;

namespace OpenDroneSimulator
{
    /// <summary>
    /// Reads pilot inputs from keyboard, mouse, and joystick / RC-controller devices
    /// and exposes normalised channel values to the DroneController.
    ///
    /// Input mapping (see DronePhysics.md for the full table):
    ///
    ///   Keyboard
    ///   --------
    ///   W / S            → Throttle  +/−
    ///   A / D            → Yaw       −/+
    ///   Arrow Up / Down  → Pitch     +/−
    ///   Arrow Left/Right → Roll      −/+
    ///
    ///   Mouse
    ///   -----
    ///   Mouse X          → Roll  (scaled by mouseSensitivity)
    ///   Mouse Y          → Pitch (scaled by mouseSensitivity)
    ///   Left button held → Throttle increment
    ///   Right button held→ Yaw via Mouse X
    ///
    ///   Joystick / Gamepad (Mode 2)
    ///   ---------------------------
    ///   Left  stick X    → Yaw
    ///   Left  stick Y    → Throttle
    ///   Right stick X    → Roll
    ///   Right stick Y    → Pitch
    ///   (Dead-zone applied via unityDeadZone)
    /// </summary>
    public class DroneInputHandler : MonoBehaviour
    {
        // ── Inspector parameters ─────────────────────────────────────────────

        [Header("Keyboard")]
        [Tooltip("Rate at which keyboard throttle changes per second.")]
        [SerializeField] private float throttleIncrement = 0.5f;

        [Header("Mouse")]
        [Tooltip("Mouse axis sensitivity multiplier (roll / pitch).")]
        [SerializeField] private float mouseSensitivity = 2.0f;

        [Tooltip("Rate at which mouse-button throttle increments per second.")]
        [SerializeField] private float mouseThrottleRate = 0.4f;

        [Header("Joystick")]
        [Tooltip("Dead-zone radius applied to raw joystick axes (0–1).")]
        [SerializeField] [Range(0f, 0.3f)] private float joystickDeadZone = 0.05f;

        [Header("Input Axis Names (Unity Input Manager)")]
        [Tooltip("Input Manager axis name for joystick left-stick horizontal (Yaw).")]
        [SerializeField] private string axisLeftX = "Horizontal";
        [SerializeField] private string axisLeftY = "Vertical";
        [Tooltip("Input Manager axis name for joystick right-stick horizontal (Roll).")]
        [SerializeField] private string axisRightX = "RightStickX";
        [SerializeField] private string axisRightY = "RightStickY";

        // ── Exposed channel values ────────────────────────────────────────────

        /// <summary>Collective throttle in [0, 1].</summary>
        public float Throttle { get; private set; }

        /// <summary>Roll command in [−1, +1]. Positive = roll right.</summary>
        public float Roll { get; private set; }

        /// <summary>Pitch command in [−1, +1]. Positive = pitch forward.</summary>
        public float Pitch { get; private set; }

        /// <summary>Yaw command in [−1, +1]. Positive = yaw right (CW from above).</summary>
        public float Yaw { get; private set; }

        // ── Runtime state ─────────────────────────────────────────────────────

        private bool _joystickDetected;

        // ── Unity lifecycle ───────────────────────────────────────────────────

        private void Start()
        {
            DetectJoystick();
        }

        private void Update()
        {
            DetectJoystick();

            if (_joystickDetected)
                ReadJoystickInput();
            else
                ReadKeyboardMouseInput();
        }

        // ── Private helpers ───────────────────────────────────────────────────

        private void DetectJoystick()
        {
            string[] joysticks = Input.GetJoystickNames();
            _joystickDetected = false;
            foreach (string name in joysticks)
            {
                if (!string.IsNullOrEmpty(name))
                {
                    _joystickDetected = true;
                    break;
                }
            }
        }

        private void ReadJoystickInput()
        {
            float leftX  = ApplyDeadZone(GetAxisSafe(axisLeftX));
            float leftY  = ApplyDeadZone(GetAxisSafe(axisLeftY));
            float rightX = ApplyDeadZone(GetAxisSafe(axisRightX));
            float rightY = ApplyDeadZone(GetAxisSafe(axisRightY));

            // Mode 2 RC layout: left stick = throttle / yaw, right stick = roll / pitch
            // Left stick Y is usually inverted on RC transmitters (push forward = positive)
            Throttle = Mathf.Clamp01((leftY + 1f) * 0.5f);  // remap [−1,+1] → [0,1]
            Yaw   =  leftX;
            Roll  =  rightX;
            Pitch = -rightY; // invert: stick forward = pitch forward
        }

        private void ReadKeyboardMouseInput()
        {
            // ── Throttle ────────────────────────────────────────────────────
            float throttleDelta = 0f;
            if (Input.GetKey(KeyCode.W))
                throttleDelta += throttleIncrement * Time.deltaTime;
            if (Input.GetKey(KeyCode.S))
                throttleDelta -= throttleIncrement * Time.deltaTime;
            if (Input.GetMouseButton(0))
                throttleDelta += mouseThrottleRate * Time.deltaTime;

            Throttle = Mathf.Clamp01(Throttle + throttleDelta);

            // ── Yaw ─────────────────────────────────────────────────────────
            float yaw = 0f;
            if (Input.GetKey(KeyCode.A)) yaw -= 1f;
            if (Input.GetKey(KeyCode.D)) yaw += 1f;
            // Right mouse button: use mouse X for yaw instead of roll
            bool rightMouseHeld = Input.GetMouseButton(1);
            if (rightMouseHeld)
                yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            Yaw = Mathf.Clamp(yaw, -1f, 1f);

            // ── Roll ─────────────────────────────────────────────────────────
            float roll = 0f;
            if (Input.GetKey(KeyCode.LeftArrow))  roll -= 1f;
            if (Input.GetKey(KeyCode.RightArrow)) roll += 1f;
            if (!rightMouseHeld)
                roll += Input.GetAxis("Mouse X") * mouseSensitivity;
            Roll = Mathf.Clamp(roll, -1f, 1f);

            // ── Pitch ────────────────────────────────────────────────────────
            float pitch = 0f;
            if (Input.GetKey(KeyCode.UpArrow))   pitch += 1f;
            if (Input.GetKey(KeyCode.DownArrow)) pitch -= 1f;
            pitch += Input.GetAxis("Mouse Y") * mouseSensitivity;
            Pitch = Mathf.Clamp(pitch, -1f, 1f);
        }

        private float ApplyDeadZone(float value)
        {
            if (Mathf.Abs(value) < joystickDeadZone) return 0f;
            // Re-normalise so that the edge of the dead-zone maps to 0
            float sign = Mathf.Sign(value);
            return sign * (Mathf.Abs(value) - joystickDeadZone) / (1f - joystickDeadZone);
        }

        private static float GetAxisSafe(string axisName)
        {
            try { return Input.GetAxis(axisName); }
            catch { return 0f; }
        }
    }
}
