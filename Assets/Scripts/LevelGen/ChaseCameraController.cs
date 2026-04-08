using UnityEngine;

namespace OpenDroneSimulator.LevelGen
{
    /// <summary>
    /// Simple chase / follow camera.  Attaches to a Camera GameObject and
    /// smoothly follows a target transform using a configurable world-space offset.
    ///
    /// The offset is applied in the target's local space so the camera always
    /// trails behind and above the drone regardless of heading.
    /// </summary>
    public class ChaseCameraController : MonoBehaviour
    {
        [Tooltip("The transform to follow (e.g. the drone root).")]
        public Transform Target;

        [Tooltip("Camera offset in the target's local space.")]
        public Vector3 Offset = new Vector3(0f, 1.5f, -3f);

        [Tooltip("Position smoothing speed. Higher = snappier.")]
        [SerializeField] private float positionSmoothing = 6f;

        [Tooltip("Rotation smoothing speed.")]
        [SerializeField] private float rotationSmoothing = 8f;

        private void LateUpdate()
        {
            if (Target == null) return;

            // Desired world-space position: offset in target local space
            Vector3 desiredPos = Target.TransformPoint(Offset);
            transform.position = Vector3.Lerp(
                transform.position, desiredPos,
                positionSmoothing * Time.deltaTime);

            // Look at a point slightly ahead of the target
            Vector3 lookTarget = Target.position + Target.forward * 2f;
            Quaternion desiredRot = Quaternion.LookRotation(
                lookTarget - transform.position, Vector3.up);
            transform.rotation = Quaternion.Slerp(
                transform.rotation, desiredRot,
                rotationSmoothing * Time.deltaTime);
        }
    }
}
