using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The frame as the camera at rest sees it: pure, so a layout can ask "is this spot in the picture" without a Camera.</summary>
    public readonly struct RestFrame
    {
        readonly Vector3 position; readonly Quaternion inverseRotation; readonly float tanHalfFov, aspect;

        public RestFrame(Vector3 position, Quaternion rotation, float verticalFovDegrees, float aspect)
        {
            this.position = position; inverseRotation = Quaternion.Inverse(rotation);
            tanHalfFov = Mathf.Tan(verticalFovDegrees * 0.5f * Mathf.Deg2Rad); this.aspect = aspect;
        }

        public static RestFrame Of(Camera camera) => new RestFrame(camera.transform.position, camera.transform.rotation, camera.fieldOfView, camera.aspect);

        /// <summary>x, y in 0..1 inside the frame; (-1, -1) behind the camera.</summary>
        public Vector2 Viewport(Vector3 world)
        {
            var local = inverseRotation * (world - position);
            if (local.z <= 0.01f) return new Vector2(-1f, -1f);
            return new Vector2(0.5f + 0.5f * local.x / (local.z * tanHalfFov * aspect), 0.5f + 0.5f * local.y / (local.z * tanHalfFov));
        }

        /// <summary>Inside the frame by <paramref name="margin"/> (viewport units) on the four sides; false behind the camera.</summary>
        public bool Contains(Vector3 world, float margin)
        {
            var local = inverseRotation * (world - position);
            if (local.z <= 0.01f) return false;
            var v = Viewport(world);
            return v.x >= margin && v.x <= 1f - margin && v.y >= margin && v.y <= 1f - margin;
        }
    }
}
