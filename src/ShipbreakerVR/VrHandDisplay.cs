using System.Collections.Generic;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipbreakerVR
{
    // The hand display (Raik, 2026-12-09, release 0.35.0, experimental): the left palm turned towards the face lights
    // up a green power symbol over it, a hologram (semi-transparent, a little coarse, with scan lines); touched with the
    // right index finger it opens a window beside the hand, much larger than the hand, with the suit's settings: thrust,
    // stabilization and HUD, as the VR options have them (VrOptions.HandRows), changed with arrows touched as the
    // symbol is. It looks like the game's options with a yellow frame with round corners, dark and see-through, with
    // noise and scan lines over it, flickering a little. The symbol stays at the window's upper left corner, at the
    // hand, and closes it when touched again; so does looking away from it for CloseAfter seconds, or the left hand
    // taking a tool or a hold.
    // Near the symbol or the window the right index finger points with the grip alone (VrHands, WantsPoint), even with
    // hand gestures off; its tip presses, else the tip ahead of the controller (as VrButtons).
    // World-space UI on a layer the VR camera draws (the default layer when it does), like the contract desk's keyboard
    // (VrDeskKeyboard): canvases of plain images and the HUD's own font, textures made here, no shader of its own.
    // Sizes in meters at world scale 1; one unit of the window's canvas is a millimeter.
    internal static class VrHandDisplay
    {
        // The palm faces the eyes within about 55 degrees, and the eyes look at the hand within about 50.
        public const float FacingCos = 0.55f;
        public const float LookCos = 0.65f;
        // The symbol: this far over the palm, this large; touched within Touch of its middle, again once Away from it.
        private const float Lift = 0.04f;
        private const float IconSize = 0.045f;
        private const float Touch = 0.025f;
        private const float Away = 0.05f;
        // Shown or hidden within this.
        private const float Fade = 0.15f;
        // The window closes once not looked at (LookCos of its middle) this long.
        public const float CloseAfter = 10f;
        // Near the symbol (within this of it) or the window (within this before its face) the finger points.
        private const float PointNear = 0.2f;
        // The window, mm: its width, the room for its title, each row, its margin; the symbol's middle this far left of
        // its left edge and below its top.
        private const float Width = 460f;
        private const float Title = 42f;
        private const float RowHeight = 21f;
        private const float Margin = 14f;
        private const float IconLeft = 30f;
        private const float IconDown = 22f;
        // A touch on the window: the tip within Press mm of its face over an arrow, armed again Rearm mm before it.
        public const float Press = 8f;
        public const float Rearm = 20f;
        // The window follows the hand this smoothly (s), slower while a finger is at it.
        private const float Follow = 0.08f;
        private const float FollowTouching = 0.5f;

        private static readonly Color Green = new Color(0.35f, 1f, 0.55f, 0.85f);
        private static readonly Color Yellow = new Color(1f, 0.78f, 0.12f, 0.9f);
        private static readonly Color Text = new Color(0.86f, 1f, 0.94f, 0.92f);
        private static readonly Color Back = new Color(0.02f, 0.07f, 0.06f, 0.55f);
        private static readonly Color Arrow = new Color(1f, 0.78f, 0.12f, 0.16f);
        private static readonly Color ArrowNear = new Color(1f, 0.78f, 0.12f, 0.42f);
        private static readonly Color ArrowPressed = new Color(1f, 0.85f, 0.3f, 0.8f);

        // The right index finger should point (VrHands), as of the last frame.
        public static bool WantsPoint { get; private set; }
        public static bool Open { get; private set; }

        private sealed class Shown
        {
            public VrOptions.HandRow Row;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Value;
            public Image Less;
            public Image More;
            public Rect LessArea;
            public Rect MoreArea;
            public string NameWas;
            public string ValueWas;
            // Each arrow pressed again only once the tip has left it (Presses).
            public bool LessArmed = true;
            public bool MoreArmed = true;
        }

        private static readonly List<Shown> Rows = new List<Shown>();
        private static GameObject icon;
        private static RawImage iconImage;
        private static RawImage iconGlow;
        private static RawImage palmGlow;
        private static GameObject window;
        private static CanvasGroup windowGroup;
        private static RawImage noise;
        private static RawImage lines;
        private static Texture2D powerTexture, glowTexture, noiseTexture, linesTexture, frameTexture, fillTexture;
        private static Sprite frameSprite, fillSprite;
        private static TMP_FontAsset font;
        private static float height;
        private static float shown;
        private static bool armed = true;
        private static Image pressedArrow;
        private static float pressedUntil;
        private static float lookedAt;
        private static Vector3 windowAt;
        private static Quaternion windowTurn;
        private static bool windowPlaced;
        private static int layer = -1;
        private static int logs;
        private static bool failed;

        // Whether the palm faces the eyes and the eyes look at it.
        internal static bool Facing(Vector3 palm, Vector3 normal, Vector3 eye, Vector3 eyeForward)
        {
            var toEye = eye - palm;
            if (toEye.sqrMagnitude < 1e-6f) return false;
            toEye.Normalize();
            return Vector3.Dot(normal.normalized, toEye) >= FacingCos && Vector3.Dot(eyeForward.normalized, -toEye) >= LookCos;
        }

        // The window's height in mm for so many rows.
        internal static float HeightFor(int rows) => Title + rows * RowHeight + Margin;

        // A touch on the window's face, a point in its canvas (mm, z towards its back): whether it presses, with armed
        // telling whether it may.
        internal static bool Presses(Vector3 local, Rect area, ref bool armedNow)
        {
            var over = area.Contains(new Vector2(local.x, local.y));
            if (!over || local.z < -Rearm) armedNow = true;
            if (!over || !armedNow || Mathf.Abs(local.z) > Press) return false;
            armedNow = false;
            return true;
        }

        // From VrFrame, once the rig is placed.
        public static void Update()
        {
            WantsPoint = false;
            var camera = VrCamera.Instance != null ? VrCamera.Instance.Camera : null;
            var hand = VrHand.Left;
            var free = hand.State == HandState.Empty && !VrClimb.TryGetHold(VrInput.Left, out _);
            if (!VrXr.IsRunning || !VrSettings.HandDisplay.Value || !VrAim.Active || camera == null || !free
                || !VrHands.TryGetArm(true, out _, out _, out var wrist, out var knuckles) || !VrClimb.TryGetPalm(VrInput.Left, out var normal))
            {
                if (Open) Close("the left hand is busy or the game not in play");
                Hide();
                return;
            }
            var scale = VrCamera.WorldScale;
            var eye = camera.transform;
            var palm = (wrist + knuckles) * 0.5f;
            var at = palm + normal.normalized * (Lift * scale);
            var facing = Facing(palm, normal, eye.position, eye.forward);
            if (icon == null && !failed)
            {
                try { Build(); }
                catch (System.Exception e)
                {
                    failed = true;
                    Plugin.Log.LogError($"Hand display: could not be made: {e}");
                    Release();
                }
            }
            if (icon == null) return;
            shown = Mathf.MoveTowards(shown, facing || Open ? 1f : 0f, Time.unscaledDeltaTime / Fade);
            var tip = RightTip(out var gripAt);
            if (shown <= 0f)
            {
                icon.SetActive(false);
                armed = true;
                return;
            }
            icon.SetActive(true);
            var toEye = eye.position - at;
            icon.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-toEye, eye.up));
            icon.transform.localScale = Vector3.one * (IconSize * scale / 100f);
            palmGlow.transform.SetPositionAndRotation(palm + normal.normalized * (0.004f * scale), Quaternion.LookRotation(-normal, knuckles - wrist));
            var flicker = Flicker();
            iconImage.color = new Color(Green.r, Green.g, Green.b, Green.a * shown * flicker);
            iconGlow.color = new Color(Green.r, Green.g, Green.b, 0.25f * shown * flicker);
            palmGlow.color = new Color(Green.r, Green.g, Green.b, 0.3f * shown * flicker);
            // Near the symbol the finger points.
            if (gripAt.HasValue && Vector3.Distance(gripAt.Value, at) < PointNear * scale) WantsPoint = true;
            if (tip.HasValue && shown >= 0.5f)
            {
                var distance = Vector3.Distance(tip.Value, at);
                if (distance > Away * scale) armed = true;
                else if (armed && distance < Touch * scale)
                {
                    armed = false;
                    VrInput.Right.Buzz(0.5f, 0.04f);
                    if (Open) Close("its symbol touched");
                    else OpenWindow(at, eye);
                }
            }
            if (Open) Window(at, eye, tip, gripAt, flicker);
        }

        private static void OpenWindow(Vector3 at, Transform eye)
        {
            Open = true;
            windowPlaced = false;
            lookedAt = Time.unscaledTime;
            window.SetActive(true);
            foreach (var row in Rows) row.NameWas = row.ValueWas = null;
            if (logs++ < 30) Plugin.Log.LogInfo($"Hand display: opened, {Rows.Count} rows, on layer {layer}, font '{(font != null ? font.name : "none")}'");
        }

        private static void Close(string why)
        {
            Open = false;
            if (window != null) window.SetActive(false);
            if (logs++ < 30) Plugin.Log.LogInfo($"Hand display: closed, {why}");
        }

        private static void Hide()
        {
            shown = 0f;
            armed = true;
            if (icon != null) icon.SetActive(false);
        }

        private static void Window(Vector3 at, Transform eye, Vector3? tip, Vector3? gripAt, float flicker)
        {
            var scale = VrCamera.WorldScale;
            var up = eye.up;
            var turn = Quaternion.LookRotation(at - eye.position, up);
            var right = turn * Vector3.right;
            var upward = turn * Vector3.up;
            var mm = 0.001f * scale;
            // The symbol at the window's upper left corner, outside it.
            var center = at + right * ((IconLeft + Width * 0.5f) * mm) - upward * ((height * 0.5f - IconDown) * mm);
            var t = window.transform;
            var touching = tip.HasValue && windowPlaced && Mathf.Abs(t.InverseTransformPoint(tip.Value).z) < 50f;
            if (!windowPlaced)
            {
                windowAt = center;
                windowTurn = Quaternion.LookRotation(center - eye.position, up);
                windowPlaced = true;
            }
            else
            {
                var k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / (touching ? FollowTouching : Follow));
                windowAt = Vector3.Lerp(windowAt, center, k);
                windowTurn = Quaternion.Slerp(windowTurn, Quaternion.LookRotation(windowAt - eye.position, up), k);
            }
            t.SetPositionAndRotation(windowAt, windowTurn);
            t.localScale = Vector3.one * mm;
            windowGroup.alpha = flicker;
            // Noise jumping about, scan lines running down.
            if (Time.frameCount % 2 == 0) noise.uvRect = new Rect(Random.value, Random.value, Width / 3f / 128f, height / 3f / 128f);
            lines.uvRect = new Rect(0f, -Time.unscaledTime * 0.6f, 1f, height / 3f);
            // Looked at, or closed after a while.
            var toWindow = (windowAt - eye.position).normalized;
            if (Vector3.Dot(eye.forward, toWindow) >= LookCos) lookedAt = Time.unscaledTime;
            else if (Time.unscaledTime - lookedAt > CloseAfter)
            {
                Close($"not looked at for {CloseAfter:0} s");
                return;
            }
            // The finger points near the window's face.
            if (gripAt.HasValue)
            {
                var g = t.InverseTransformPoint(gripAt.Value);
                if (g.z > -PointNear * 1000f && g.z < 60f && g.x > -Width * 0.5f - 100f && g.x < Width * 0.5f + 100f && g.y > -height * 0.5f - 100f && g.y < height * 0.5f + 100f) WantsPoint = true;
            }
            var local = tip.HasValue ? t.InverseTransformPoint(tip.Value) : new Vector3(1e4f, 1e4f, -1e4f);
            foreach (var row in Rows)
            {
                var name = row.Row.Label();
                if (name != row.NameWas) row.Name.text = row.NameWas = name;
                if (row.Row.Heading) continue;
                var value = row.Row.Value();
                if (value != row.ValueWas) row.Value.text = row.ValueWas = value;
                var usable = row.Row.Usable();
                row.Name.alpha = row.Value.alpha = usable ? 1f : 0.35f;
                Arrows(row, row.LessArea, row.Less, -1, local, usable, ref row.LessArmed);
                Arrows(row, row.MoreArea, row.More, 1, local, usable, ref row.MoreArmed);
            }
        }

        private static void Arrows(Shown row, Rect area, Image arrow, int step, Vector3 local, bool usable, ref bool armedNow)
        {
            var near = area.Contains(new Vector2(local.x, local.y)) && local.z > -40f && local.z < Press;
            if (Presses(local, area, ref armedNow) && usable)
            {
                row.Row.Step(step);
                pressedArrow = arrow;
                pressedUntil = Time.unscaledTime + 0.15f;
                VrInput.Right.Buzz(0.4f, 0.03f);
                if (logs++ < 60) Plugin.Log.LogInfo($"Hand display: '{row.Row.Label()}' {(step < 0 ? "back" : "on")} to '{row.Row.Value()}'");
            }
            arrow.color = arrow == pressedArrow && Time.unscaledTime < pressedUntil ? ArrowPressed : near && usable ? ArrowNear : Arrow;
        }

        // The right index finger's tip while known, else the tip ahead of the controller; and the controller's grip.
        private static Vector3? RightTip(out Vector3? gripAt)
        {
            gripAt = null;
            if (!VrInput.Right.TryGetGripPose(out var gripLocal, out _) || !VrInput.Right.TryGetAimRotation(out var aimLocal)) return null;
            if (!VrToolModels.TrackingToWorld(gripLocal, aimLocal, out var grip, out var aim)) return null;
            gripAt = grip;
            if (VrHand.Right.State == HandState.Empty && VrHands.TryGetFingerTips(VrInput.Right, out var tips)) return tips[0];
            return grip + aim * Vector3.forward * (0.03f * VrCamera.WorldScale);
        }

        // Mostly steady, now and then a quick dip.
        private static float Flicker()
        {
            var t = Time.unscaledTime;
            var dip = Mathf.PerlinNoise(t * 7f, 0.3f) > 0.82f ? 0.6f : 1f;
            return dip * (0.9f + 0.1f * Mathf.PerlinNoise(t * 23f, 1.7f));
        }

        private static void Build()
        {
            var camera = VrCamera.Instance.Camera;
            var mask = camera.cullingMask;
            layer = (mask & 1) != 0 ? 0 : -1;
            for (var i = 0; layer < 0 && i < 32; i++)
                if ((mask & (1 << i)) != 0 && i != 5) layer = i;
            if (layer < 0) layer = 0;
            foreach (var text in Object.FindObjectsOfType<TextMeshProUGUI>())
                if (text.font != null) { font = text.font; break; }
            Textures();

            icon = Canvas("ShipbreakerVR Hand display symbol", new Vector2(100f, 100f));
            iconGlow = Picture(icon.transform, glowTexture, new Rect(-80f, -80f, 160f, 160f));
            iconImage = Picture(icon.transform, powerTexture, new Rect(-50f, -50f, 100f, 100f));
            // A faint light on the palm, where the symbol comes from; its own canvas, flat on the palm.
            var palm = Canvas("ShipbreakerVR Hand display palm", new Vector2(100f, 100f));
            palm.transform.SetParent(icon.transform, false);
            palmGlow = Picture(palm.transform, glowTexture, new Rect(-50f, -50f, 100f, 100f));
            palm.transform.localScale = Vector3.one;

            var rows = VrOptions.HandRows(
                (VrOptions.L("THRUST", "SCHUBSTEUERUNG"), new ConfigEntryBase[] { VrSettings.ThrustMode, VrSettings.ControlScheme, VrSettings.ShooterAim, VrSettings.VtolRollWay, VrSettings.ThrustDeadzone, VrSettings.ThrustFull }),
                (VrOptions.L("STABILIZATION", "STABILISIERUNG"), new ConfigEntryBase[] { VrSettings.Stabilized, VrSettings.BrakeAssist }),
                (VrOptions.L("HUD", "HUD"), new ConfigEntryBase[] { VrSettings.HudSteadying, VrSettings.GrappleTargetDisplay, VrSettings.HudMarkers, VrSettings.LeverNames }));
            height = HeightFor(rows.Count);
            window = Canvas("ShipbreakerVR Hand display window", new Vector2(Width, height));
            windowGroup = window.AddComponent<CanvasGroup>();
            Sliced(window.transform, fillSprite, new Rect(-Width * 0.5f, -height * 0.5f, Width, height), Back);
            noise = Picture(window.transform, noiseTexture, new Rect(-Width * 0.5f + 4f, -height * 0.5f + 4f, Width - 8f, height - 8f));
            noise.color = new Color(0.7f, 1f, 0.85f, 0.09f);
            lines = Picture(window.transform, linesTexture, new Rect(-Width * 0.5f + 4f, -height * 0.5f + 4f, Width - 8f, height - 8f));
            lines.color = new Color(0.7f, 1f, 0.85f, 0.14f);
            Sliced(window.transform, frameSprite, new Rect(-Width * 0.5f, -height * 0.5f, Width, height), Yellow);
            var top = height * 0.5f;
            var left = -Width * 0.5f;
            Words(window.transform, VrOptions.L("SUIT CONTROLS", "ANZUGSTEUERUNG"), new Rect(left + IconLeft + 6f, top - Title + 6f, Width - 2f * IconLeft, Title - 12f), 17f, Yellow, TextAlignmentOptions.Left, true);
            var y = top - Title;
            foreach (var row in rows)
            {
                var line = new Rect(left + Margin, y - RowHeight, Width - 2f * Margin, RowHeight);
                var shownRow = new Shown { Row = row };
                if (row.Heading)
                {
                    shownRow.Name = Words(window.transform, "", new Rect(line.x, line.y, line.width, line.height), 10f, Yellow, TextAlignmentOptions.BottomLeft, true);
                }
                else
                {
                    shownRow.Name = Words(window.transform, "", new Rect(line.x + 8f, line.y, 230f, line.height), 11f, Text, TextAlignmentOptions.Left, false);
                    var right = line.xMax;
                    shownRow.MoreArea = new Rect(right - 26f, line.y + 2f, 26f, line.height - 4f);
                    shownRow.LessArea = new Rect(right - 186f, line.y + 2f, 26f, line.height - 4f);
                    shownRow.Less = Box(window.transform, shownRow.LessArea, "<");
                    shownRow.More = Box(window.transform, shownRow.MoreArea, ">");
                    shownRow.Value = Words(window.transform, "", new Rect(right - 160f, line.y, 134f, line.height), 11f, Text, TextAlignmentOptions.Center, false);
                }
                Rows.Add(shownRow);
                y -= RowHeight;
            }
            window.SetActive(false);
            icon.SetActive(false);
            Plugin.Log.LogInfo($"Hand display: made, {Rows.Count} rows, window {Width:0}x{height:0} mm, layer {layer}, font '{(font != null ? font.name : "none")}'");
        }

        private static GameObject Canvas(string name, Vector2 size)
        {
            var made = new GameObject(name) { layer = layer };
            var canvas = made.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)made.transform).sizeDelta = size;
            Object.DontDestroyOnLoad(made);
            return made;
        }

        private static RectTransform Place(Transform parent, string name, Rect area)
        {
            var made = new GameObject(name) { layer = layer };
            var rect = made.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = area.size;
            rect.anchoredPosition = area.center;
            return rect;
        }

        private static RawImage Picture(Transform parent, Texture texture, Rect area)
        {
            var image = Place(parent, texture.name, area).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        private static Image Sliced(Transform parent, Sprite sprite, Rect area, Color color)
        {
            var image = Place(parent, sprite.name, area).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image Box(Transform parent, Rect area, string what)
        {
            var box = Sliced(parent, fillSprite, area, Arrow);
            box.pixelsPerUnitMultiplier = 3f;
            Words(box.transform, what, new Rect(-area.width * 0.5f, -area.height * 0.5f, area.width, area.height), 13f, Yellow, TextAlignmentOptions.Center, true);
            return box;
        }

        private static TextMeshProUGUI Words(Transform parent, string text, Rect area, float size, Color color, TextAlignmentOptions align, bool bold)
        {
            var words = Place(parent, "Words", area).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) words.font = font;
            words.text = text;
            words.fontSize = size;
            words.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            words.alignment = align;
            words.color = color;
            words.raycastTarget = false;
            words.enableWordWrapping = false;
            words.overflowMode = TextOverflowModes.Ellipsis;
            return words;
        }

        // The power symbol (a ring open at the top with a bar through the gap), a soft glow, noise, scan lines and the
        // frame's rounded rectangle, all white, colored by their images. The symbol coarse on purpose, with lines.
        private static void Textures()
        {
            const int n = 48;
            powerTexture = Made("ShipbreakerVR power symbol", n, n, (x, y) =>
            {
                var dx = (x + 0.5f) / n * 2f - 1f;
                var dy = (y + 0.5f) / n * 2f - 1f;
                var r = Mathf.Sqrt(dx * dx + dy * dy);
                var gap = Mathf.Abs(Mathf.Atan2(dx, dy)) < 0.6f;
                var ring = !gap && Mathf.Abs(r - 0.66f) < 0.11f;
                var bar = Mathf.Abs(dx) < 0.1f && dy > 0.05f && dy < 0.92f;
                var a = ring || bar ? 1f : 0f;
                if (y % 3 == 0) a *= 0.55f;
                return a;
            });
            glowTexture = Made("ShipbreakerVR glow", 32, 32, (x, y) =>
            {
                var dx = (x + 0.5f) / 16f - 1f;
                var dy = (y + 0.5f) / 16f - 1f;
                var r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                return (1f - r) * (1f - r);
            });
            var random = new System.Random(7);
            noiseTexture = Made("ShipbreakerVR noise", 128, 128, (x, y) => (float)random.NextDouble());
            noiseTexture.filterMode = FilterMode.Point;
            linesTexture = Made("ShipbreakerVR scan lines", 1, 4, (x, y) => y == 2 ? 1f : y == 1 ? 0.3f : 0f);
            linesTexture.filterMode = FilterMode.Point;
            // A rounded rectangle 64 px square, corners of 26 px; the frame a line of 5 px, the fill all of it.
            const int s = 64;
            const float corner = 26f, line = 5f;
            frameTexture = Made("ShipbreakerVR frame", s, s, (x, y) => Mathf.Clamp01(line * 0.5f + 0.5f - Mathf.Abs(Rounded(x, y, s, corner) + line * 0.5f)));
            fillTexture = Made("ShipbreakerVR fill", s, s, (x, y) => Mathf.Clamp01(0.5f - Rounded(x, y, s, corner)));
            frameTexture.wrapMode = fillTexture.wrapMode = TextureWrapMode.Clamp;
            // 1.6 px a millimeter: corners of about 16 mm, the frame's line about 3 mm.
            var border = new Vector4(corner + 2f, corner + 2f, corner + 2f, corner + 2f);
            frameSprite = Sprite.Create(frameTexture, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 1.6f, 0, SpriteMeshType.FullRect, border);
            fillSprite = Sprite.Create(fillTexture, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 1.6f, 0, SpriteMeshType.FullRect, border);
            frameSprite.name = frameTexture.name;
            fillSprite.name = fillTexture.name;
        }

        // The distance of a pixel's middle from a rounded square's edge, negative inside.
        private static float Rounded(int x, int y, int size, float corner)
        {
            var half = size * 0.5f;
            var px = Mathf.Abs(x + 0.5f - half) - (half - corner);
            var py = Mathf.Abs(y + 0.5f - half) - (half - corner);
            var outside = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(px, py), 0f) - corner + 0.5f;
        }

        private static Texture2D Made(string name, int width, int heightPx, System.Func<int, int, float> alpha)
        {
            var texture = new Texture2D(width, heightPx, TextureFormat.RGBA32, false) { name = name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Repeat };
            var pixels = new Color32[width * heightPx];
            for (var y = 0; y < heightPx; y++)
                for (var x = 0; x < width; x++)
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(x, y)) * 255f));
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        public static void Release()
        {
            Open = false;
            WantsPoint = false;
            if (icon != null) Object.Destroy(icon);
            if (window != null) Object.Destroy(window);
            foreach (var o in new Object[] { powerTexture, glowTexture, noiseTexture, linesTexture, frameTexture, fillTexture, frameSprite, fillSprite })
                if (o != null) Object.Destroy(o);
            icon = window = null;
            powerTexture = glowTexture = noiseTexture = linesTexture = frameTexture = fillTexture = null;
            frameSprite = fillSprite = null;
            Rows.Clear();
            shown = 0f;
        }
    }
}
