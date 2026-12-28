using BBI.Unity.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipbreakerVR
{
    // Button hints on the hand (Raik, 2026-12-28: "an option, as in VTOL VR, that the buttons' functions are projected in
    // when one holds a tool, say: short yellow lines from the hand to the button and its function in one or two words";
    // "grip and trigger need no explaining, only the extra functions"). So A and B only (X and Y in the left hand), on
    // the grapple and the cutter; the demo charges and the detonator have only the trigger. The words follow what the
    // buttons do right now, as VrToolInput.Buttons reads them.
    // A small world-space canvas per hand, turned to the eyes. It is always in the foreground, however the tool is turned
    // (Raik, the same day: "always, very important"): its materials ask no depth, so neither tool nor hand nor anything
    // else covers it (InFront). One unit is a millimeter at NormalDistance.
    internal static class VrButtonHints
    {
        static VrButtonHints() => VrSession.OnUnload("button hints", Release);

        public enum Mode { Aus, Kurz, Immer }

        // What the tool in the hand is doing, as far as its buttons change with it.
        internal enum Use { None, Grapple, Hooked, Tethers, Placing, Splitsaw, Stinger }

        // Kurz: shown this long after taking the tool and after each change of its mode; a hooked part or a tether being
        // placed comes and goes all the time, so those only the first Lessons times.
        internal const float ShortTime = 5f;
        internal const int Lessons = 5;
        private const float Fade = 0.2f;
        // An arm stretched out aims: the hints fade out between these distances from the eyes (m).
        private const float FadeFrom = 0.6f;
        private const float FadeTo = 0.7f;
        // Shown only with the hand within about 50 degrees of the middle of the view.
        private const float LookCos = 0.64f;
        private const float NormalDistance = 0.45f;
        private const float Nearer = 0.04f;

        // The buttons from the grip pose, along the aim pose's axes, for the right hand (mirrored for the left): estimated
        // from the Touch controllers, not measured.
        private static readonly Vector3 AtA = new Vector3(-0.010f, 0.030f, 0.028f);
        private static readonly Vector3 AtB = new Vector3(-0.004f, 0.034f, 0.043f);

        private static readonly Color Yellow = new Color(1f, 0.85f, 0.3f, 1f);
        private static readonly Color Back = new Color(0.02f, 0.03f, 0.05f, 0.55f);

        private sealed class Line
        {
            public GameObject Root;
            public Image Dot, Slant, Straight, Plate;
            public readonly Image[] Key = new Image[4];
            public TextMeshProUGUI Letter, Words, More;
            public float Height;
        }

        private sealed class Side
        {
            public GameObject Root;
            public CanvasGroup Group;
            public Line A, B;
            public Use Now;
            public bool Unlocked;
            public float Until;
            public float Alpha;
        }

        private static readonly Side Left = new Side(), Right = new Side();
        // After the other see-through things, still within HDRP's range for them.
        private const int Queue = 3050;
        private static Material boxes;
        private static TMP_FontAsset font;
        private static int layer;
        private static int lessons;
        private static int logs;
        private static bool failed;

        internal static Use UseOf(EquipmentController.Equipment tool, bool tetherMode, bool trigger, bool hooked, bool stinger)
        {
            if (tool == EquipmentController.Equipment.CuttingTool) return stinger ? Use.Stinger : Use.Splitsaw;
            if (tool != EquipmentController.Equipment.GrappleHook) return Use.None;
            if (tetherMode) return trigger ? Use.Placing : Use.Tethers;
            return trigger && hooked ? Use.Hooked : Use.Grapple;
        }

        // A use that comes and goes with the trigger, not a mode.
        internal static bool Passing(Use use) => use == Use.Hooked || use == Use.Placing;

        // Whether a change to that use starts the short showing. Back from a passing use the mode is the one shown before.
        internal static bool Starts(Use before, Use now, int lessonsSoFar)
        {
            if (now == Use.None || now == before) return false;
            if (Passing(now)) return lessonsSoFar < Lessons;
            return !(before == Use.Hooked && now == Use.Grapple) && !(before == Use.Placing && now == Use.Tethers);
        }

        // How far the hints fade for an arm stretched out, 1 near the eyes.
        internal static float Near(float distance) => Mathf.Clamp01((FadeTo - distance) / (FadeTo - FadeFrom));

        // What A does, a second line for A held, and what B does; null where a button does nothing.
        private static (string A, string More, string B) WordsFor(Use use, bool unlocked)
        {
            switch (use)
            {
                case Use.Grapple: return (VrOptions.L("Push", "Abstoßen"), null, unlocked ? VrOptions.L("Tether mode", "Tether-Modus") : null);
                case Use.Hooked: return (VrOptions.L("Throw", "Werfen"), null, VrOptions.L("Reel in", "Heranziehen"));
                case Use.Tethers: return (VrOptions.L("Remove tether", "Seil lösen"), VrOptions.L("hold: all", "halten: alle"), VrOptions.L("Grapple mode", "Greifmodus"));
                case Use.Placing: return (null, null, VrOptions.L("Cancel tether", "Seil abbrechen"));
                case Use.Splitsaw: return (VrOptions.L("Turn the line", "Linie drehen"), null, VrOptions.L("Stinger", "Stinger"));
                case Use.Stinger: return (null, null, VrOptions.L("Splitsaw", "Splitsaw"));
                default: return (null, null, null);
            }
        }

        // From VrFrame, once the rig is placed and the tools are in the hands.
        public static void Update()
        {
            var mode = VrSettings.ButtonHints != null ? VrSettings.ButtonHints.Value : Mode.Aus;
            var camera = VrCamera.Instance != null ? VrCamera.Instance.Camera : null;
            var on = mode != Mode.Aus && !failed && camera != null && VrXr.IsRunning && VrAim.Active && !VrAdjust.On;
            Show(Left, VrHand.Left, mode, on, camera);
            Show(Right, VrHand.Right, mode, on, camera);
        }

        private static void Show(Side side, VrHand hand, Mode mode, bool on, Camera camera)
        {
            var use = on && hand.HoldsTool ? Current(hand) : Use.None;
            if (use == Use.None || !VrAim.TryGetHand(hand.Input, out var grip, out var turn))
            {
                Hide(side);
                return;
            }
            if (side.Root == null && !Build(side, hand, camera)) return;
            var unlocked = VrTetherMode.Unlocked;
            if (use != side.Now || unlocked != side.Unlocked)
            {
                if (Starts(side.Now, use, lessons))
                {
                    side.Until = Time.unscaledTime + ShortTime;
                    if (Passing(use)) lessons++;
                }
                // A passing use past its lessons shows nothing of its own while the mode's hints still stand: they would
                // be wrong for as long as it lasts, so they change as well.
                side.Now = use;
                side.Unlocked = unlocked;
                Write(side, hand);
            }
            var scale = VrCamera.WorldScale;
            var eye = camera.transform;
            var mirror = hand.IsLeft ? -1f : 1f;
            var a = grip + turn * new Vector3(AtA.x * mirror, AtA.y, AtA.z) * scale;
            var b = grip + turn * new Vector3(AtB.x * mirror, AtB.y, AtB.z) * scale;
            var middle = (a + b) * 0.5f;
            var toHand = middle - eye.position;
            var distance = toHand.magnitude / scale;
            var ahead = distance > 0.05f ? toHand / (distance * scale) : eye.forward;
            var wanted = (mode == Mode.Immer || Time.unscaledTime < side.Until) && Vector3.Dot(eye.forward, ahead) >= LookCos;
            side.Alpha = Mathf.MoveTowards(side.Alpha, wanted ? Near(distance) : 0f, Time.unscaledDeltaTime / Fade);
            var shown = side.Alpha > 0f;
            if (side.Root.activeSelf != shown) side.Root.SetActive(shown);
            if (!shown) return;
            side.Group.alpha = side.Alpha;
            var t = side.Root.transform;
            var size = Mathf.Clamp(distance / NormalDistance, 0.7f, 1.6f);
            t.SetPositionAndRotation(middle - ahead * (Nearer * scale), Quaternion.LookRotation(ahead, eye.up));
            t.localScale = Vector3.one * (0.001f * scale * size);
            Draw(side.A, Seen(t, eye.position, a), mirror);
            Draw(side.B, Seen(t, eye.position, b), mirror);
        }

        private static Use Current(VrHand hand)
        {
            var tool = hand.Tool;
            var hook = tool == EquipmentController.Equipment.GrappleHook ? GameRefs.Grapple : null;
            var rope = hook != null ? VrToolInput.RopeOf(hook) : null;
            var cutter = tool == EquipmentController.Equipment.CuttingTool ? GameRefs.Cutter : null;
            return UseOf(tool, VrTetherMode.Applies(tool), hand.Input.Trigger.Down, rope != null && rope.IsInitialized && !rope.IsTraveling,
                cutter != null && cutter.CurrentMode == CuttingToolController.CutterMode.Scalpel);
        }

        // Where a point lies on the canvas as the eyes see it.
        private static Vector2 Seen(Transform canvas, Vector3 eye, Vector3 point)
        {
            var e = canvas.InverseTransformPoint(eye);
            var p = canvas.InverseTransformPoint(point);
            var depth = p.z - e.z;
            return Mathf.Abs(depth) < 1e-3f ? new Vector2(p.x, p.y) : (Vector2)(e + (p - e) * (-e.z / depth));
        }

        private static void Hide(Side side)
        {
            side.Now = Use.None;
            side.Alpha = 0f;
            side.Until = 0f;
            if (side.Root != null && side.Root.activeSelf) side.Root.SetActive(false);
        }

        private static void Write(Side side, VrHand hand)
        {
            var words = WordsFor(side.Now, side.Unlocked);
            // The Index has A and B on both controllers.
            var ab = !hand.IsLeft || hand.Input.ForceSensed;
            Write(side.A, ab ? "A" : "X", words.A, words.More, hand.IsLeft);
            Write(side.B, ab ? "B" : "Y", words.B, null, hand.IsLeft);
            if (logs++ < 40) Plugin.Log.LogInfo($"Button hints: {hand.Name} hand, {side.Now}: {side.A.Letter.text} '{words.A}'{(words.More != null ? $" ({words.More})" : "")}, {side.B.Letter.text} '{words.B}'");
        }

        private static void Write(Line line, string key, string words, string more, bool left)
        {
            line.Root.SetActive(words != null);
            if (words == null) return;
            line.Letter.text = key;
            line.Words.text = words;
            line.More.text = more ?? "";
            line.More.gameObject.SetActive(more != null);
            var wide = Mathf.Max(line.Words.GetPreferredValues(words).x, more != null ? line.More.GetPreferredValues(more).x : 0f);
            var side = left ? -1f : 1f;
            var high = more != null ? 20f : 12f;
            var plate = (RectTransform)line.Plate.transform;
            plate.sizeDelta = new Vector2(wide + KeySize + 7f, high + 1f);
            plate.anchoredPosition = new Vector2(side * (LabelFrom + (wide + KeySize + 7f) * 0.5f - 1f), line.Height - (high - 12f) * 0.5f);
        }

        private const float LabelFrom = 40f;
        private const float KeySize = 11f;
        private const float WordsWide = 90f;

        private static void Draw(Line line, Vector2 button, float mirror)
        {
            if (!line.Root.activeSelf) return;
            ((RectTransform)line.Dot.transform).anchoredPosition = button;
            var bend = new Vector2(mirror * (LabelFrom - 10f), line.Height);
            Stretch(line.Slant, button, bend);
            Stretch(line.Straight, bend, new Vector2(mirror * LabelFrom, line.Height));
        }

        private static void Stretch(Image image, Vector2 from, Vector2 to)
        {
            var rect = (RectTransform)image.transform;
            var way = to - from;
            rect.anchoredPosition = (from + to) * 0.5f;
            rect.sizeDelta = new Vector2(way.magnitude + LineWide, LineWide);
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
        }

        private const float LineWide = 0.9f;

        // Drawn over whatever lies nearer (as VrUtil.OverlayMaterial).
        private static Material InFront(Material material)
        {
            material.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            material.renderQueue = Queue;
            return material;
        }

        private static bool Build(Side side, VrHand hand, Camera camera)
        {
            try
            {
                var mask = camera.cullingMask;
                layer = 0;
                for (var i = 0; (mask & (1 << layer)) == 0 && i < 32; i++)
                    if ((mask & (1 << i)) != 0 && i != 5) layer = i;
                if (font == null)
                    foreach (var text in Object.FindObjectsOfType<TextMeshProUGUI>())
                        if (text.font != null) { font = text.font; break; }
                side.Root = new GameObject($"ShipbreakerVR Button hints {hand.Name}") { layer = layer };
                Object.DontDestroyOnLoad(side.Root);
                var canvas = side.Root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.sortingOrder = 100;
                if (boxes == null) boxes = InFront(VrUtil.OverlayMaterial());
                side.Group = side.Root.AddComponent<CanvasGroup>();
                side.A = Made(side.Root.transform, 8f, hand.IsLeft);
                side.B = Made(side.Root.transform, 30f, hand.IsLeft);
                if (logs++ < 40) Plugin.Log.LogInfo($"Button hints: made for the {hand.Name} hand, layer {layer}, font '{(font != null ? font.name : "none")}', always in front (boxes '{boxes.shader.name}', words '{side.A.Words.fontMaterial.shader.name}')");
                return true;
            }
            catch (System.Exception e)
            {
                failed = true;
                Plugin.Log.LogError($"Button hints: could not be made: {e}");
                Release();
                return false;
            }
        }

        private static Line Made(Transform parent, float height, bool left)
        {
            var line = new Line { Height = height, Root = new GameObject("Hint") { layer = layer } };
            var root = line.Root.AddComponent<RectTransform>();
            root.SetParent(parent, false);
            root.sizeDelta = Vector2.zero;
            var side = left ? -1f : 1f;
            line.Plate = Box(root, Vector2.zero, Vector2.zero, Back);
            line.Slant = Box(root, Vector2.zero, Vector2.zero, Yellow);
            line.Straight = Box(root, Vector2.zero, Vector2.zero, Yellow);
            line.Dot = Box(root, Vector2.zero, new Vector2(2.6f, 2.6f), Yellow);
            var key = new Vector2(side * (LabelFrom + KeySize * 0.5f), height);
            const float half = KeySize * 0.5f;
            line.Key[0] = Box(root, key + new Vector2(0f, half), new Vector2(KeySize + LineWide, LineWide), Yellow);
            line.Key[1] = Box(root, key - new Vector2(0f, half), new Vector2(KeySize + LineWide, LineWide), Yellow);
            line.Key[2] = Box(root, key + new Vector2(half, 0f), new Vector2(LineWide, KeySize), Yellow);
            line.Key[3] = Box(root, key - new Vector2(half, 0f), new Vector2(LineWide, KeySize), Yellow);
            line.Letter = Text(root, key, new Vector2(KeySize, KeySize), 8.5f, TextAlignmentOptions.Center);
            var at = new Vector2(side * (LabelFrom + KeySize + 3.5f + WordsWide * 0.5f), height);
            var align = left ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
            line.Words = Text(root, at, new Vector2(WordsWide, 12f), 8.5f, align);
            line.More = Text(root, at - new Vector2(0f, 9f), new Vector2(WordsWide, 9f), 6.5f, align);
            return line;
        }

        private static RectTransform Place(Transform parent, string name, Vector2 at, Vector2 size)
        {
            var rect = new GameObject(name) { layer = layer }.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Box(Transform parent, Vector2 at, Vector2 size, Color color)
        {
            var image = Place(parent, "Box", at, size).gameObject.AddComponent<Image>();
            image.material = boxes;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI Text(Transform parent, Vector2 at, Vector2 size, float height, TextAlignmentOptions align)
        {
            var text = Place(parent, "Text", at, size).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            InFront(text.fontMaterial);
            text.fontSize = height;
            text.alignment = align;
            text.color = Yellow;
            text.raycastTarget = false;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }

        public static void Release()
        {
            foreach (var side in new[] { Left, Right })
            {
                if (side.Root != null) Object.Destroy(side.Root);
                side.Root = null;
                side.Group = null;
                side.A = side.B = null;
                Hide(side);
            }
            if (boxes != null) Object.Destroy(boxes);
            boxes = null;
        }
    }
}
