using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ShipbreakerVR
{
    // The platform the tools are fitted on (VrAdjust; Raik, 2026-12-27: "a copy of the platform, really only the
    // platform, without the kiosk, the railings all round, 30 to 40 metres above the start, so that we are in the sun").
    // The game's own platform is one piece with the MasterJack's tower (SO_MasterJax_Antenna1), drawn from a combined
    // mesh that cannot be read while the game runs; so it is built here to its measures (the deck's six corners, 26 cm
    // thick, posts and handrail 50 cm above it), with a railing on all six sides, and wears the material the game has
    // loaded for the original. Nothing of the game is copied into the mod. It has no colliders: the player is held there.
    // Two lamps without shadows at the mirror light the player's front: facing the station the sun is behind them.
    internal static class VrAdjustDeck
    {
        private const string Original = "SO_MasterJax_Antenna1";
        // The deck's corners in m, from its middle (x right, z to the station), clockwise seen from above; its top is 0.
        private static readonly Vector2[] Corners =
        {
            new Vector2(-3.88f, 0.98f), new Vector2(-2.71f, 3.00f), new Vector2(2.71f, 3.00f),
            new Vector2(3.88f, 0.98f), new Vector2(1.17f, -3.72f), new Vector2(-1.17f, -3.72f),
        };
        private const float Thick = 0.26f;
        private const float RailTop = 0.5f;
        private const float RailHigh = 0.1f;
        private const float RailWide = 0.17f;
        // Where the player's eyes and the mirror are on it, along the way to the station.
        public const float StandAt = -1.2f;
        public const float MirrorAt = 1.8f;
        // Each lamp's share of the sun's light on the player.
        private const float LampShare = 0.35f;

        private static GameObject placed;
        private static Mesh mesh;
        private static Material plain;

        public static void Build(Vector3 middle, Quaternion turn)
        {
            Remove();
            placed = new GameObject("ShipbreakerVR Adjust Platform");
            placed.transform.SetPositionAndRotation(middle, turn);
            mesh = Shape();
            placed.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = placed.AddComponent<MeshRenderer>();
            var original = GameObject.Find(Original);
            var from = original != null ? original.GetComponent<MeshRenderer>() : null;
            var look = from != null ? from.sharedMaterial : null;
            if (look == null) look = plain = VrAdjustMirror.Unlit(new Color(0.12f, 0.12f, 0.13f), null);
            else renderer.renderingLayerMask = from.renderingLayerMask;
            renderer.sharedMaterial = look;
            var lux = Lamps();
            Plugin.Log.LogInfo($"Adjust: platform at {middle}, {mesh.triangles.Length / 3} triangles, drawn with '{look.name}'{(from == null ? " (the original not found)" : "")}; two lamps against a sun of {lux:0.0} lux");
        }

        public static void Remove()
        {
            if (placed != null) Object.Destroy(placed);
            if (mesh != null) Object.Destroy(mesh);
            if (plain != null) Object.Destroy(plain);
            placed = null;
            mesh = null;
            plain = null;
        }

        private static float Lamps()
        {
            var lux = 0f;
            foreach (var light in Object.FindObjectsOfType<HDAdditionalLightData>())
                if (light.isActiveAndEnabled && light.type == HDLightType.Directional) lux = Mathf.Max(lux, light.intensity);
            if (lux <= 0f) return 0f;
            foreach (var side in new[] { -1f, 1f })
            {
                var at = new Vector3(side * 1.1f, 2.3f, MirrorAt - 0.1f);
                var lamp = new GameObject("ShipbreakerVR Adjust Lamp");
                lamp.transform.SetParent(placed.transform, false);
                lamp.transform.localPosition = at;
                var data = lamp.AddHDLight(HDLightTypeAndShape.Point);
                data.SetIntensity(LampShare * lux * (at - new Vector3(0f, 1.2f, StandAt)).sqrMagnitude, LightUnit.Candela);
                data.SetRange(9f);
                data.SetColor(new Color(1f, 0.97f, 0.93f));
                data.EnableShadows(false);
                data.volumetricDimmer = 0f;
            }
            return lux;
        }

        // The deck and its railing as one mesh; the picture's places are the original's (T_MasterJax_01: the deck laid
        // flat, 5 % of the picture a metre; the edge's and the handrail's strips along their length).
        internal static Mesh Shape()
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            void Face(Vector3 normal, Vector3[] corners, Vector2[] places)
            {
                var first = points.Count;
                for (var i = 0; i < corners.Length; i++)
                {
                    points.Add(corners[i]);
                    normals.Add(normal);
                    uvs.Add(places[i]);
                }
                var clockwise = Vector3.Dot(Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]), normal) > 0f;
                for (var i = 1; i + 1 < corners.Length; i++)
                {
                    triangles.Add(first);
                    triangles.Add(first + (clockwise ? i : i + 1));
                    triangles.Add(first + (clockwise ? i + 1 : i));
                }
            }

            // A square bar: from its lower middle line's ends, along, with the way across it.
            void Bar(Vector3 from, Vector3 to, Vector3 across, Vector3 up, float wide, float high)
            {
                var length = (to - from).magnitude;
                var half = across * (wide / 2f);
                var rise = up * high;
                var ring = new[] { from - half, from + half, from + half + rise, from - half + rise };
                var along = to - from;
                var u0 = 0.328f;
                var u1 = u0 + 0.0261f * length;
                var ways = new[] { -up, across, up, -across };
                for (var i = 0; i < 4; i++)
                {
                    var j = (i + 1) % 4;
                    var v = 0.160f + 0.005f * i;
                    Face(ways[i], new[] { ring[i], ring[j], ring[j] + along, ring[i] + along },
                        new[] { new Vector2(u0, v), new Vector2(u0, v + 0.005f), new Vector2(u1, v + 0.005f), new Vector2(u1, v) });
                }
                Face(-along.normalized, ring, new[] { new Vector2(u0, 0.16f), new Vector2(u0 + 0.004f, 0.16f), new Vector2(u0 + 0.004f, 0.165f), new Vector2(u0, 0.165f) });
                Face(along.normalized, new[] { ring[0] + along, ring[1] + along, ring[2] + along, ring[3] + along },
                    new[] { new Vector2(u0, 0.16f), new Vector2(u0 + 0.004f, 0.16f), new Vector2(u0 + 0.004f, 0.165f), new Vector2(u0, 0.165f) });
            }

            var n = Corners.Length;
            var top = new Vector3[n];
            var bottom = new Vector3[n];
            var flat = new Vector2[n];
            for (var i = 0; i < n; i++)
            {
                top[i] = new Vector3(Corners[i].x, 0f, Corners[i].y);
                bottom[i] = top[i] + Vector3.down * Thick;
                flat[i] = new Vector2(0.196f + Corners[i].x * 0.05025f, 0.636f + Corners[i].y * 0.05045f);
            }
            Face(Vector3.up, top, flat);
            Face(Vector3.down, bottom, flat);
            for (var i = 0; i < n; i++)
            {
                var j = (i + 1) % n;
                var way = (top[j] - top[i]).normalized;
                var outward = Vector3.Cross(way, Vector3.up).normalized;
                if (Vector3.Dot(outward, (top[i] + top[j]) / 2f) < 0f) outward = -outward;
                var u = 0.271f + 0.0314f * (top[j] - top[i]).magnitude;
                Face(outward, new[] { bottom[i], top[i], top[j], bottom[j] },
                    new[] { new Vector2(0.271f, 0.987f), new Vector2(0.271f, 0.994f), new Vector2(u, 0.994f), new Vector2(u, 0.987f) });
                // The handrail a little inside the edge, from post to post, a post at each corner.
                var a = Inset(i);
                var b = Inset(j);
                Bar(a + Vector3.up * (RailTop - RailHigh), b + Vector3.up * (RailTop - RailHigh), outward, Vector3.up, RailWide, RailHigh);
                var into = -new Vector3(a.x, 0f, a.z).normalized;
                Bar(a, a + Vector3.up * RailTop, Vector3.Cross(Vector3.up, into), into, RailWide, RailWide);
            }
            var made = new Mesh { name = "ShipbreakerVR adjust platform", hideFlags = HideFlags.HideAndDontSave };
            made.SetVertices(points);
            made.SetNormals(normals);
            made.SetUVs(0, uvs);
            made.SetTriangles(triangles, 0);
            made.RecalculateTangents();
            made.RecalculateBounds();
            return made;
        }

        private static Vector3 Inset(int i)
        {
            var corner = new Vector3(Corners[i].x, 0f, Corners[i].y);
            return corner - corner.normalized * (RailWide * 0.6f);
        }
    }
}
