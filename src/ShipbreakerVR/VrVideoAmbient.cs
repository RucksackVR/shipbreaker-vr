using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ShipbreakerVR
{
    // Light round the flight video at a new career's start (Raik, 2026-12-27, an experiment: "like the ambient light
    // of TVs, which casts the picture coarsely onto the wall"). Behind the video lies a half sphere round the eyes,
    // 90 degrees to every side of the video. Each of its points takes the colour of the video's edge nearest to it, as
    // Ambilight takes the colour of the picture's edge strips: the picture shrunk to a few texels (halving it again and
    // again, so each texel is the average of its part), eased over time against flicker (an exponential average, as
    // Hyperion and others smooth their LEDs), and fading out the further it lies from the video. Under the light the
    // room darkens a little, as a wall in a dark room. VrSettings.VideoSurround, Anzeige/FlugvideoUmgebung.
    internal static class VrVideoAmbient
    {
        static VrVideoAmbient() => VrSession.OnUnload("video ambient light", Release);

        public enum Surround { Aus, Umgebungslicht }

        // The picture shrunk to this many texels: each edge texel is the colour of one strip of the edge.
        private const int SmallWidth = 16, SmallHeight = 9;
        // How fast the light follows the picture, per second (an exponential average).
        private const float Follow = 6f;
        // The half sphere lies this much further than the video, so it is behind it.
        private const float Behind = 1.4f;
        // Its grid, per side.
        private const int Steps = 48;
        // How far the light reaches past the video's edge, in degrees.
        private const float Spread = 70f;
        // How dark the room gets under the light, at most.
        private const float Darkening = 0.75f;

        private static RenderTexture small, eased;
        private static RenderTexture[] chain = new RenderTexture[0];
        private static Material easeMaterial, lightMaterial, darkMaterial;
        private static Mesh dome;
        private static float domeX, domeY;
        private static int easedFrame = -1;
        private static bool fresh = true;
        private static string sourceLogged;

        internal static bool On => VrSettings.VideoSurround != null && VrSettings.VideoSurround.Value == Surround.Umgebungslicht;

        // The video's own picture (a RawImage under the flight canvas), or else the whole UI picture.
        private static Texture Source(Transform flight, Texture ui)
        {
            Texture found = null;
            if (flight != null)
                foreach (var image in flight.GetComponentsInChildren<RawImage>(false))
                    if (image.isActiveAndEnabled && image.texture != null && (found == null || image.texture.width > found.width)) found = image.texture;
            var source = found != null ? found : ui;
            var name = source != null ? $"{(found != null ? "the video's picture" : "the UI picture")} {source.name} {source.width}x{source.height}" : "nothing";
            if (name != sourceLogged)
            {
                sourceLogged = name;
                Plugin.Log.LogInfo($"Video ambient light: takes its colours from {name}");
            }
            return source;
        }

        // Once a frame, before the eyes are drawn: shrinks the picture and eases the light towards it.
        internal static void Update(CommandBuffer cmd, Transform flight, Texture ui)
        {
            if (!On || easedFrame == Time.frameCount) return;
            easedFrame = Time.frameCount;
            var source = Source(flight, ui);
            if (source == null || source.width < 2 || source.height < 2) return;
            Prepare(source.width, source.height);

            Texture from = source;
            foreach (var step in chain)
            {
                cmd.Blit(from, step);
                from = step;
            }
            cmd.Blit(from, small);
            if (fresh)
            {
                cmd.Blit(small, eased);
                fresh = false;
            }
            else
            {
                easeMaterial.color = new Color(1f, 1f, 1f, 1f - Mathf.Exp(-Follow * Time.unscaledDeltaTime));
                cmd.Blit(small, eased, easeMaterial);
            }
        }

        // For each eye: the half sphere round the eyes, before the video is drawn over it. eye is where the eyes are,
        // turn the video's facing, distance how far it is, halfX and halfY its half sizes at one meter.
        internal static void Draw(CommandBuffer cmd, Vector3 eye, Quaternion turn, float distance, float halfX, float halfY)
        {
            if (!On || eased == null || fresh) return;
            Build(halfX, halfY);
            var matrix = Matrix4x4.TRS(eye, turn, Vector3.one * distance * Behind);
            cmd.DrawMesh(dome, matrix, darkMaterial, 0, 0);
            cmd.DrawMesh(dome, matrix, lightMaterial, 0, 1);
        }

        // Each point of the half sphere: where on the video's edge its colour comes from, how strong the light is and
        // how dark the room. Directions as seen from the eyes, z towards the video; halfX and halfY at one meter.
        internal static void Point(Vector3 direction, float halfX, float halfY, out Vector2 uv, out float light, out float dark)
        {
            var z = Mathf.Max(direction.z, 1e-4f);
            var x = Mathf.Clamp(direction.x / z, -halfX, halfX);
            var y = Mathf.Clamp(direction.y / z, -halfY, halfY);
            uv = new Vector2(0.5f + 0.5f * x / halfX, 0.5f + 0.5f * y / halfY);
            var nearest = new Vector3(x, y, 1f).normalized;
            var past = Vector3.Angle(nearest, direction) / Spread;
            var fall = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(past));
            // Towards the half sphere's rim everything fades out, so no edge shows at 90 degrees.
            var rim = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(direction.z / 0.35f));
            light = fall * fall * rim;
            dark = Darkening * Mathf.Sqrt(fall) * rim;
        }

        private static void Build(float halfX, float halfY)
        {
            if (dome != null && Mathf.Approximately(domeX, halfX) && Mathf.Approximately(domeY, halfY)) return;
            if (dome == null) dome = new Mesh { name = "ShipbreakerVR video ambient light", hideFlags = HideFlags.HideAndDontSave };
            domeX = halfX;
            domeY = halfY;
            var count = (Steps + 1) * (Steps + 1);
            var vertices = new Vector3[count];
            var uvs = new Vector2[count];
            var lights = new Color[count];
            var darks = new Color[count];
            for (var j = 0; j <= Steps; j++)
                for (var i = 0; i <= Steps; i++)
                {
                    var yaw = (i / (float)Steps - 0.5f) * Mathf.PI;
                    var pitch = (j / (float)Steps - 0.5f) * Mathf.PI;
                    var direction = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
                    var k = j * (Steps + 1) + i;
                    Point(direction, halfX, halfY, out uvs[k], out var light, out var dark);
                    vertices[k] = direction;
                    lights[k] = new Color(1f, 1f, 1f, light);
                    darks[k] = new Color(0f, 0f, 0f, dark);
                }
            var triangles = new int[Steps * Steps * 6];
            var t = 0;
            for (var j = 0; j < Steps; j++)
                for (var i = 0; i < Steps; i++)
                {
                    var a = j * (Steps + 1) + i;
                    var b = a + 1;
                    var c = a + Steps + 1;
                    var d = c + 1;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }
            // Two submeshes over the same points: the darkening with its own colours, then the light. One mesh
            // carries one set of colours, so the darkening's go in through a second copy of the points.
            var all = new Vector3[count * 2];
            var allUv = new Vector2[count * 2];
            var allColors = new Color[count * 2];
            for (var k = 0; k < count; k++)
            {
                all[k] = all[k + count] = vertices[k];
                allUv[k] = allUv[k + count] = uvs[k];
                allColors[k] = darks[k];
                allColors[k + count] = lights[k];
            }
            var second = new int[triangles.Length];
            for (var k = 0; k < triangles.Length; k++) second[k] = triangles[k] + count;
            dome.Clear();
            dome.subMeshCount = 2;
            dome.vertices = all;
            dome.uv = allUv;
            dome.colors = allColors;
            dome.SetTriangles(triangles, 0);
            dome.SetTriangles(second, 1);
            dome.RecalculateBounds();
            Plugin.Log.LogInfo($"Video ambient light: half sphere built for a video of {2f * Mathf.Atan(halfX) * Mathf.Rad2Deg:0}° x {2f * Mathf.Atan(halfY) * Mathf.Rad2Deg:0}°");
        }

        private static void Prepare(int width, int height)
        {
            if (small == null)
            {
                small = Texture("small", SmallWidth, SmallHeight);
                eased = Texture("eased", SmallWidth, SmallHeight);
                easeMaterial = VrUtil.OverlayMaterial();
                darkMaterial = VrUtil.OverlayMaterial();
                lightMaterial = VrUtil.OverlayMaterial();
                lightMaterial.mainTexture = eased;
                fresh = true;
            }
            // Halving down to the small size, so every texel of it averages its part of the picture.
            var steps = 0;
            for (int w = width / 2, h = height / 2; w > SmallWidth * 2 || h > SmallHeight * 2; w /= 2, h /= 2) steps++;
            if (chain.Length == steps && (steps == 0 || chain[0].width == Mathf.Max(width / 2, 1) && chain[0].height == Mathf.Max(height / 2, 1))) return;
            foreach (var old in chain) Destroy(old);
            chain = new RenderTexture[steps];
            int cw = width, ch = height;
            for (var i = 0; i < steps; i++)
            {
                cw = Mathf.Max(cw / 2, 1);
                ch = Mathf.Max(ch / 2, 1);
                chain[i] = Texture($"step {i}", cw, ch);
            }
            Plugin.Log.LogInfo($"Video ambient light: {width}x{height} shrunk in {steps} steps to {SmallWidth}x{SmallHeight}");
        }

        private static RenderTexture Texture(string name, int width, int height)
        {
            var texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf)
            {
                name = "ShipbreakerVR video ambient " + name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.Create();
            return texture;
        }

        // A new video, or the light switched on again: start from the picture, not from the last one.
        internal static void Reset() => fresh = true;

        private static void Destroy(RenderTexture texture)
        {
            if (texture == null) return;
            texture.Release();
            Object.Destroy(texture);
        }

        private static void Release()
        {
            foreach (var step in chain) Destroy(step);
            chain = new RenderTexture[0];
            Destroy(small);
            Destroy(eased);
            small = eased = null;
            if (easeMaterial != null) Object.Destroy(easeMaterial);
            if (lightMaterial != null) Object.Destroy(lightMaterial);
            if (darkMaterial != null) Object.Destroy(darkMaterial);
            easeMaterial = lightMaterial = darkMaterial = null;
            if (dome != null) Object.Destroy(dome);
            dome = null;
            fresh = true;
            sourceLogged = null;
        }
    }
}
