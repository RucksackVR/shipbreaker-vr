using UnityEngine;

namespace ShipbreakerVR
{
    // Plain geometry for testing a ray against shapes without colliders (VrVisorGlass: the hands before the sun).
    internal static class RayShapes
    {
        // Whether the segments a-b and c-d come closer than radius.
        internal static bool SegmentsCloser(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float radius)
        {
            var u = b - a;
            var v = d - c;
            var w = a - c;
            var uu = Vector3.Dot(u, u);
            var uv = Vector3.Dot(u, v);
            var vv = Vector3.Dot(v, v);
            var uw = Vector3.Dot(u, w);
            var vw = Vector3.Dot(v, w);
            var den = uu * vv - uv * uv;
            var s = den > 1e-9f ? Mathf.Clamp01((uv * vw - vv * uw) / den) : 0f;
            var t = vv > 1e-9f ? Mathf.Clamp01((uv * s + vw) / vv) : 0f;
            s = uu > 1e-9f ? Mathf.Clamp01((uv * t - uw) / uu) : 0f;
            return ((a + u * s) - (c + v * t)).sqrMagnitude < radius * radius;
        }

        // Whether the ray from a point along a direction (unit) meets the turned box within reach.
        internal static bool RayHitsBox(Vector3 from, Vector3 direction, float reach, Vector3 center, Quaternion turn, Vector3 half)
        {
            // The turn back (a unit quaternion's conjugate).
            var back = new Quaternion(-turn.x, -turn.y, -turn.z, turn.w);
            var origin = back * (from - center);
            var along = back * direction;
            var near = 0f;
            var far = reach;
            for (var axis = 0; axis < 3; axis++)
            {
                if (Mathf.Abs(along[axis]) < 1e-8f)
                {
                    if (Mathf.Abs(origin[axis]) > half[axis]) return false;
                    continue;
                }
                var t0 = (-half[axis] - origin[axis]) / along[axis];
                var t1 = (half[axis] - origin[axis]) / along[axis];
                if (t0 > t1) (t0, t1) = (t1, t0);
                near = Mathf.Max(near, t0);
                far = Mathf.Min(far, t1);
                if (near > far) return false;
            }
            return true;
        }
    }
}
