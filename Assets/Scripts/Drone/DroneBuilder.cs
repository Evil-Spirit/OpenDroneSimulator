using OpenDroneSimulator.LevelGen;
using UnityEngine;

namespace OpenDroneSimulator
{
    /// <summary>
    /// Runtime factory that assembles a complete drone GameObject hierarchy
    /// from Unity primitives and wires up all control scripts.
    ///
    /// Hierarchy produced
    /// ------------------
    ///   Drone  (root)
    ///   ├── Body          — flattened box (fuselage)
    ///   ├── Arm_FL        — thin box arm
    ///   │   └── Motor_FL  — cylinder nacelle + DroneMotor
    ///   ├── Arm_FR
    ///   │   └── Motor_FR
    ///   ├── Arm_BL
    ///   │   └── Motor_BL
    ///   └── Arm_BR
    ///       └── Motor_BR
    ///
    /// Components added to root
    /// ------------------------
    ///   Rigidbody, DroneController, DroneInputHandler
    /// </summary>
    public static class DroneBuilder
    {
        /// <summary>
        /// Creates a fully wired drone at the given world position.
        /// </summary>
        /// <param name="position">Spawn position (bottom of drone).</param>
        /// <param name="bodyColor">Colour of the drone body.</param>
        /// <param name="armColor">Colour of the arms.</param>
        /// <param name="motorColor">Colour of the motor nacelles.</param>
        /// <param name="propColor">Colour of the propeller discs.</param>
        /// <returns>The root drone GameObject.</returns>
        public static GameObject Build(
            Vector3 position,
            Color bodyColor  = default,
            Color armColor   = default,
            Color motorColor = default,
            Color propColor  = default)
        {
            // Default colours
            if (bodyColor  == default) bodyColor  = new Color(0.15f, 0.15f, 0.15f);
            if (armColor   == default) armColor   = new Color(0.20f, 0.20f, 0.20f);
            if (motorColor == default) motorColor = new Color(0.05f, 0.05f, 0.05f);
            if (propColor  == default) propColor  = new Color(0.9f,  0.9f,  0.9f, 0.6f);

            // Materials
            var matBody  = LevelGenUtils.CreateMaterial(bodyColor,  "Mat_DroneBody");
            var matArm   = LevelGenUtils.CreateMaterial(armColor,   "Mat_DroneArm");
            var matMotor = LevelGenUtils.CreateMaterial(motorColor, "Mat_DroneMotor");
            var matProp  = LevelGenUtils.CreateMaterial(propColor,  "Mat_DroneProp");

            // ── Root ──────────────────────────────────────────────────────────
            var root = new GameObject("Drone");
            root.transform.position = position + Vector3.up * 0.1f;

            // ── Rigidbody ─────────────────────────────────────────────────────
            var rb         = root.AddComponent<Rigidbody>();
            rb.mass        = 0.8f;
            rb.drag        = 0.5f;
            rb.angularDrag = 0.8f;

            // ── Body ──────────────────────────────────────────────────────────
            var body = LevelGenUtils.SpawnBox(
                root.transform.position,
                new Vector3(0.22f, 0.06f, 0.22f),
                matBody, "Body", root.transform);

            // ── Arms and Motors (X-configuration) ────────────────────────────
            //   Arm offset (local): ±0.18 m X, ±0.18 m Z
            const float armOffset = 0.18f;
            var motorOffsets = new (string label, Vector3 localPos, int spin)[]
            {
                ("FL", new Vector3(-armOffset,  0f,  armOffset), -1), // Front-Left  CW
                ("FR", new Vector3( armOffset,  0f,  armOffset),  1), // Front-Right CCW
                ("BL", new Vector3(-armOffset,  0f, -armOffset),  1), // Back-Left   CCW
                ("BR", new Vector3( armOffset,  0f, -armOffset), -1), // Back-Right  CW
            };

            var motors = new DroneMotor[4];
            for (int i = 0; i < motorOffsets.Length; i++)
            {
                var (label, localPos, spin) = motorOffsets[i];

                // Arm
                Vector3 armWorldPos = root.transform.TransformPoint(localPos * 0.5f);
                float   armLen      = localPos.magnitude;
                var armGo = LevelGenUtils.SpawnBox(
                    armWorldPos,
                    new Vector3(0.04f, 0.03f, armLen),
                    matArm, "Arm_" + label, root.transform);
                armGo.transform.LookAt(root.transform.TransformPoint(localPos));
                armGo.transform.SetParent(root.transform, true);

                // Motor nacelle (cylinder)
                Vector3 nacWorldPos = root.transform.TransformPoint(localPos);
                var nacGo = LevelGenUtils.SpawnCylinder(
                    nacWorldPos + Vector3.up * 0.02f,
                    0.04f, 0.06f,
                    matMotor, "Motor_" + label, root.transform);
                nacGo.transform.SetParent(root.transform, true);

                // Propeller disc (flat scaled sphere used as disc approximation)
                var propGo = LevelGenUtils.SpawnCylinder(
                    nacWorldPos + Vector3.up * 0.055f,
                    0.11f, 0.01f,
                    matProp, "Prop_" + label, root.transform);
                propGo.transform.SetParent(root.transform, true);

                // DroneMotor component on the nacelle
                var motorComp = nacGo.AddComponent<DroneMotor>();
                motorComp.SetSpinDirection(spin);
                motors[i] = motorComp;
            }

            // ── DroneInputHandler ─────────────────────────────────────────────
            var inputHandler = root.AddComponent<DroneInputHandler>();

            // ── DroneController ───────────────────────────────────────────────
            var controller = root.AddComponent<DroneController>();
            controller.SetMotors(motors[0], motors[1], motors[2], motors[3]);

            return root;
        }
    }
}
