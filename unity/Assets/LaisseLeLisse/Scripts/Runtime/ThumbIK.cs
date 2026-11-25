using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Cyclic coordinate descent over the thumb's bones (plan 10): each joint, from the tip back, turns so the tip points at
    /// the target, a limited step at a time, for a few passes. The rig has no tip bone, so the tip is a point in the last
    /// bone's local space. Works on world rotations, the left hand's mirrored root included.
    /// </summary>
    public static class ThumbIK
    {
        public const int Iterations = 12;
        public const float MaxStepDegrees = 25f, Tolerance = 0.0005f;

        public static void Solve(Transform[] bones, Vector3 tipLocal, Vector3 target)
        {
            if (bones == null || bones.Length == 0) return;
            var last = bones[bones.Length - 1];
            for (int it = 0; it < Iterations; it++)
            {
                for (int j = bones.Length - 1; j >= 0; j--)
                {
                    var joint = bones[j];
                    Vector3 toTip = last.TransformPoint(tipLocal) - joint.position, toTarget = target - joint.position;
                    if (toTip.sqrMagnitude < 1e-10f || toTarget.sqrMagnitude < 1e-10f) continue;
                    var turn = Quaternion.FromToRotation(toTip, toTarget);
                    turn.ToAngleAxis(out float angle, out Vector3 axis);
                    if (angle > 180f) angle -= 360f;
                    if (Mathf.Abs(angle) < 1e-3f || float.IsNaN(axis.x)) continue;
                    angle = Mathf.Clamp(angle, -MaxStepDegrees, MaxStepDegrees);
                    joint.rotation = Quaternion.AngleAxis(angle, axis) * joint.rotation;
                }
                if ((last.TransformPoint(tipLocal) - target).sqrMagnitude < Tolerance * Tolerance) break;
            }
        }
    }

    /// <summary>
    /// Where the thumb touches the held pebble (plan 10): on the face that looks at the camera, a little below its middle and
    /// toward the side the thumb comes from, sliding across it with the polishing stroke (-1..1).
    /// </summary>
    public static class ThumbContact
    {
        public const float Offset = -0.15f, Span = 0.45f, Down = -0.2f;
        /// <summary>The thumb pad's thickness: the tip point sits this far off the stone.</summary>
        public const float PadMetres = 0.006f;

        public static Vector3 Direction(Vector3 toCamera, Vector3 cameraRight, Vector3 cameraUp, float stroke)
            => (toCamera.normalized + cameraRight * (Offset + Span * Mathf.Clamp(stroke, -1f, 1f)) + cameraUp * Down).normalized;
    }
}
