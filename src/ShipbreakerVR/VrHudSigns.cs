using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipbreakerVR
{
    // Pictograms in the HUD for what the suit has switched on, beside the bars in its lower middle.
    //
    // The magnetic boots (Raik, 2026-12-14): "a pictogram in the HUD that tells whether the magnetic boots are on. Right
    // beside the fuel's and the oxygen's display, as high as both together, in a square: a stylized boot with short wavy
    // lines at right angles to the sole. Always there, but only the boot and greyed out while they are off, light blue
    // (the blue of the grapple) with the lines while they are on." Only with the option Magnetstiefel.
    //
    // The helmet lamp (Raik, later that day): "the same again for the flashlight, on the left where the boots' is on the
    // right, of a similar size: something like the flashlight symbol of Half-Life 1, shining to the left; the lamp alone
    // and grey while off, the HUD's normal yellow with a cone running out to its left while on." Our own drawing of a
    // hand lamp, not that game's picture.
    //
    // The bars are four containers of the game's HUD ('PRF_HUD_Primary', read from its bundle), 141 x 22 each, in two
    // rows 30 apart: health over suit on the left, fuel over oxygen on the right. Each has its label 10 off its outer
    // end in a rect 105 wide, and 115 off that end its warning of running low ('Critical Image', 110 wide, shown below
    // a fifth). The labels are short ("TBST", "O2", "GSDH", "ANZUG" in German), so a picture goes right beyond the
    // longer of its two labels as it is written, and the warnings move outwards as far as they would lie on it. A
    // picture is a child of what holds both rows ('Bottom Center Container', under the group the HUD fades its lower
    // part with), placed from the bars' corners, so it follows the game's own layout. Two white pictures each, drawn by
    // tools/draw-boots.py and tools/draw-lamp.py (Icons/boots.png, boots_field.png, lamp.png, lamp_beam.png), tinted here.
    internal sealed class VrHudSign : MonoBehaviour
    {
        static VrHudSign() => VrSession.OnUnload("HUD signs", Release);

        private sealed class Kind
        {
            public string Name, Upper, Lower, Picture, Extra;
            // 1: right of its bars, -1: left of them.
            public float Side;
            public Color Lit;
            public Func<bool> There, On;
            public VrHudSign Sign;
        }

        private static readonly Color Off = new Color(0.62f, 0.64f, 0.67f, 0.5f);
        private static readonly Kind[] Kinds =
        {
            new Kind
            {
                Name = "boots", Upper = "PRF_HUD_Fuel_Container", Lower = "PRF_HUD_O2Bar_Container", Picture = "boots", Extra = "boots_field", Side = 1f,
                // The grapple's beam by eye: its reticle is yellow, white and red, its beam an effect.
                Lit = new Color(0.35f, 0.8f, 1f, 0.9f),
                There = () => VrSettings.MagBoots.Value, On = () => VrMagBoots.On,
            },
            new Kind
            {
                Name = "lamp", Upper = "PRF_HUD_Health_Container", Lower = "PRF_HUD_SuitIntegrity_Container", Picture = "lamp", Extra = "lamp_beam", Side = -1f,
                // The HUD's yellow (its bars, the grapple's reticle in range: 1, 0.764, 0).
                Lit = new Color(1f, 0.764f, 0f, 0.9f),
                There = () => true, On = () => VrShipLight.LampOn,
            },
        };

        private const string WarningName = "Critical Image";
        // Off the labels, and the warnings off the picture.
        private const float Gap = 8f;
        private const float Every = 0.25f;

        private static float nextTry;
        private static int tries;

        private Kind kind;
        private RectTransform upper, lower, place;
        private TextMeshProUGUI upperLabel, lowerLabel;
        private Image picture, extra;
        private readonly List<(RectTransform rect, Vector2 home)> warnings = new List<(RectTransform, Vector2)>();
        private readonly Vector3[] corners = new Vector3[4];
        private float next;
        private float moved;
        private bool shown, lit, logged;

        // From the postfix on VelocityUIController.Update: the pictures once for this HUD. The bars are looked for from
        // the speed's display upwards, in the nearest thing that holds both.
        public static void Ensure(Component hud)
        {
            if (hud == null || Time.unscaledTime < nextTry || tries >= 20) return;
            var missing = false;
            foreach (var kind in Kinds) missing |= kind.Sign == null && kind.There();
            if (!missing) return;
            nextTry = Time.unscaledTime + 1f;
            tries++;
            foreach (var kind in Kinds)
            {
                if (kind.Sign != null || !kind.There()) continue;
                var why = Make(kind, hud.transform);
                if (why != null && tries == 20) Plugin.Log.LogWarning($"HUD signs: no place for the {kind.Name}' picture ({why}), looked from '{VrUtil.Path(hud.transform)}'");
            }
        }

        // Null, or why not.
        private static string Make(Kind kind, Transform from)
        {
            RectTransform upper = null, lower = null;
            for (var t = from; t != null && (upper == null || lower == null); t = t.parent)
            {
                upper = lower = null;
                foreach (var rect in t.GetComponentsInChildren<RectTransform>(true))
                {
                    if (upper == null && rect.name.StartsWith(kind.Upper)) upper = rect;
                    else if (lower == null && rect.name.StartsWith(kind.Lower)) lower = rect;
                }
            }
            if (upper == null) return $"no '{kind.Upper}'";
            if (lower == null) return $"no '{kind.Lower}'";
            var holder = Shared(upper, lower);
            if (holder == null) return "the bars share no parent";
            var main = Picture(kind.Picture);
            var more = Picture(kind.Extra);
            if (main == null || more == null) return "its pictures did not load";
            var root = new GameObject("ShipbreakerVR " + kind.Name, typeof(RectTransform), typeof(LayoutElement));
            root.layer = holder.gameObject.layer;
            root.GetComponent<LayoutElement>().ignoreLayout = true;
            var place = (RectTransform)root.transform;
            place.SetParent(holder, false);
            place.anchorMin = place.anchorMax = place.pivot = new Vector2(0.5f, 0.5f);
            var sign = root.AddComponent<VrHudSign>();
            kind.Sign = sign;
            sign.kind = kind;
            sign.upper = upper;
            sign.lower = lower;
            sign.place = place;
            sign.upperLabel = Label(upper);
            sign.lowerLabel = Label(lower);
            sign.picture = Layer(place, kind.Picture, main);
            sign.extra = Layer(place, kind.Extra, more);
            foreach (var bar in new[] { upper, lower })
            {
                var warning = bar.Find(WarningName) as RectTransform;
                if (warning != null) sign.warnings.Add((warning, warning.anchoredPosition));
            }
            sign.Show(false, false);
            return null;
        }

        // The nearest thing both are in.
        private static RectTransform Shared(Transform a, Transform b)
        {
            for (var t = a.parent; t != null; t = t.parent)
                if (b.IsChildOf(t)) return t as RectTransform;
            return null;
        }

        // A bar's label: the text right in it that shows (its value's text is off, its warning's lies deeper).
        private static TextMeshProUGUI Label(Transform bar)
        {
            foreach (Transform child in bar)
            {
                var text = child.GetComponent<TextMeshProUGUI>();
                if (text != null && child.gameObject.activeSelf) return text;
            }
            return null;
        }

        private static Image Layer(RectTransform place, string name, Sprite sprite)
        {
            var layer = new GameObject("ShipbreakerVR " + name, typeof(RectTransform), typeof(Image));
            layer.layer = place.gameObject.layer;
            var rect = (RectTransform)layer.transform;
            rect.SetParent(place, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = layer.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private void LateUpdate()
        {
            if (upper == null || lower == null) { Destroy(gameObject); return; }
            if (!VrXr.IsRunning || !kind.There())
            {
                if (shown) { Show(false, false); Warnings(0f); }
                return;
            }
            var on = kind.On();
            if (!shown || lit != on) Show(true, on);
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Every;
            var holder = place.parent;
            var side = kind.Side;
            // The bars' rows: the lowest and the highest of their corners, and how far out their labels reach.
            float bottom = float.MaxValue, top = float.MinValue, labels = float.MinValue, warningsAt = float.MinValue;
            foreach (var bar in new[] { upper, lower })
            {
                bar.GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var local = holder.InverseTransformPoint(corner);
                    bottom = Mathf.Min(bottom, local.y);
                    top = Mathf.Max(top, local.y);
                    labels = Mathf.Max(labels, local.x * side);
                }
            }
            labels = Mathf.Max(labels, Mathf.Max(Reach(upperLabel, holder, side), Reach(lowerLabel, holder, side))) * side;
            var spot = HudSigns.Spot(labels, bottom, top, Gap, side);
            place.sizeDelta = new Vector2(spot.z, spot.z);
            place.localPosition = new Vector3(spot.x, spot.y, 0f);
            // The warnings of running low, where the game has them, and as far outwards as the picture needs.
            var some = false;
            foreach (var (rect, home) in warnings)
            {
                if (rect == null) continue;
                rect.GetWorldCorners(corners);
                var near = side > 0f ? corners[0] : corners[2];
                warningsAt = Mathf.Max(warningsAt, -side * (holder.InverseTransformPoint(near).x - (rect.anchoredPosition.x - home.x)));
                some = true;
            }
            var room = some ? HudSigns.Room(spot.x + side * spot.z * 0.5f, -side * warningsAt, Gap, side) : 0f;
            Warnings(room);
            if (logged) return;
            logged = true;
            Plugin.Log.LogInfo($"HUD signs: the {kind.Name}' picture {spot.z:0.#} square at ({spot.x:0.#}, {spot.y:0.#}) in '{VrUtil.Path(holder)}', beyond the labels reaching to {labels:0.#} ('{(upperLabel != null ? upperLabel.text : "none")}', '{(lowerLabel != null ? lowerLabel.text : "none")}'); the {warnings.Count} warnings of running low, from {(some ? (-side * warningsAt).ToString("0.#") : "nowhere")}, moved {room:0.#}");
        }

        // How far out a label's writing reaches on that side, in the holder's space, times the side (so the larger is
        // the further out): its text as it is laid out, else from its rect and the width the text asks for.
        private static float Reach(TextMeshProUGUI label, Transform holder, float side)
        {
            if (label == null || !label.gameObject.activeInHierarchy || string.IsNullOrEmpty(label.text)) return float.MinValue;
            var rect = label.rectTransform.rect;
            var written = label.textInfo != null && label.textInfo.characterCount > 0 && label.textBounds.size.x > 0f;
            var edge = side > 0f
                ? (written ? label.textBounds.max.x : rect.xMin + label.preferredWidth)
                : (written ? label.textBounds.min.x : rect.xMax - label.preferredWidth);
            return holder.InverseTransformPoint(label.transform.TransformPoint(new Vector3(edge, rect.center.y, 0f))).x * side;
        }

        private void Show(bool on, bool switchedOn)
        {
            shown = on;
            lit = switchedOn;
            picture.enabled = on;
            extra.enabled = on && switchedOn;
            var color = switchedOn ? kind.Lit : Off;
            picture.color = color;
            extra.color = color;
        }

        private void Warnings(float room)
        {
            if (Mathf.Approximately(room, moved)) return;
            moved = room;
            foreach (var (rect, home) in warnings)
                if (rect != null) rect.anchoredPosition = home + new Vector2(room, 0f);
        }

        private static readonly Dictionary<string, Sprite> Pictures = new Dictionary<string, Sprite>();

        // The mod's own picture of that name (Icons/<name>.png), white, with mip maps: it is drawn far smaller than it is.
        private static Sprite Picture(string name)
        {
            if (Pictures.TryGetValue(name, out var known) && known != null) return known;
            Sprite sprite = null;
            try
            {
                using (var stream = typeof(VrHudSign).Assembly.GetManifestResourceStream("Icons/" + name + ".png"))
                {
                    if (stream != null)
                    {
                        var bytes = new byte[stream.Length];
                        var read = 0;
                        while (read < bytes.Length)
                        {
                            var n = stream.Read(bytes, read, bytes.Length - read);
                            if (n <= 0) break;
                            read += n;
                        }
                        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "ShipbreakerVR " + name };
                        if (ImageConversion.LoadImage(texture, bytes, true))
                        {
                            texture.wrapMode = TextureWrapMode.Clamp;
                            texture.filterMode = FilterMode.Trilinear;
                            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
                            sprite.name = "ShipbreakerVR " + name;
                        }
                        else Destroy(texture);
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"HUD signs: the picture '{name}' did not load: {e.Message}");
            }
            if (sprite != null) Pictures[name] = sprite;
            return sprite;
        }

        private void OnDestroy()
        {
            Warnings(0f);
            if (kind != null && kind.Sign == this) kind.Sign = null;
        }

        private static void Release()
        {
            foreach (var kind in Kinds)
            {
                if (kind.Sign != null) { kind.Sign.Warnings(0f); Destroy(kind.Sign.gameObject); }
                kind.Sign = null;
            }
            foreach (var sprite in Pictures.Values)
                if (sprite != null) { Destroy(sprite.texture); Destroy(sprite); }
            Pictures.Clear();
            tries = 0;
            nextTry = 0f;
        }
    }

    // A picture's place in the HUD, by the numbers alone (tested). `side` is 1 for a picture right of its bars, -1 for
    // one left of them.
    internal static class HudSigns
    {
        // The picture's place: its middle (x, y) and its side's length (z). As high as both bars together, right beyond
        // their labels' outer end.
        internal static Vector3 Spot(float labelsEnd, float barsBottom, float barsTop, float gap, float side)
        {
            var length = Mathf.Max(barsTop - barsBottom, 0f);
            return new Vector3(labelsEnd + side * (gap + length * 0.5f), (barsTop + barsBottom) * 0.5f, length);
        }

        // How far the warnings of running low move (to the right positive), so that they stay off the picture: from
        // the picture's outer edge and the warnings' edge nearest to it.
        internal static float Room(float pictureEnd, float warningsStart, float gap, float side) =>
            side * Mathf.Max(side * (pictureEnd - warningsStart) + gap, 0f);
    }
}
