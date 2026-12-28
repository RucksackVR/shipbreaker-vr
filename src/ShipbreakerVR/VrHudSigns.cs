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
    // a fifth). A picture is a child of what holds both rows ('Bottom Center Container', under the group the HUD fades
    // its lower part with), placed from the bars' corners, so it follows the game's own layout. Two white pictures
    // each, drawn by tools/draw-boots.py and tools/draw-lamp.py (Icons/boots.png, boots_field.png, lamp.png,
    // lamp_beam.png), tinted here.
    //
    // Swapped (Raik, 2026-12-27: "I find it more pleasant with the boots left and the lamp right"): the boots beside health
    // and suit on the left, the lamp beside fuel and oxygen on the right, mirrored so it shines outwards.
    // Where (Raik, 2026-12-15, with a screenshot: right behind the labels the lamp's picture sat in the flight globe,
    // and the boots' had pushed the warning "NIEDRIG" away from its bar): the option Steuerung/PiktogrammPosition.
    // "Unterer Rand": in the bars' rows, beyond the labels and the warnings where the game has them, and beyond the
    // flight globe where that is in the way, so the boot is left of the globe and the lamp right of fuel's and
    // oxygen's warnings. "Mitte": both side by side in the HUD's middle, right above the bars. The warnings are not
    // moved any more.
    internal sealed class VrHudSign : MonoBehaviour
    {
        static VrHudSign() => VrSession.OnUnload("HUD signs", Release);

        private sealed class Kind
        {
            public string Name, Upper, Lower, Picture, Extra;
            // 1: right of its bars, -1: left of them.
            public float Side;
            // Drawn mirrored: the lamp's picture shines to the left, on the right it shines outwards.
            public bool Mirror;
            public Color Lit;
            public Func<bool> There, On;
            public VrHudSign Sign;
        }

        private static readonly Color Off = new Color(0.62f, 0.64f, 0.67f, 0.5f);
        private static readonly Kind[] Kinds =
        {
            new Kind
            {
                Name = "boots", Upper = "PRF_HUD_Health_Container", Lower = "PRF_HUD_SuitIntegrity_Container", Picture = "boots", Extra = "boots_field", Side = -1f,
                // The grapple's beam by eye: its reticle is yellow, white and red, its beam an effect.
                Lit = new Color(0.35f, 0.8f, 1f, 0.9f),
                There = () => VrSettings.MagBoots.Value, On = () => VrMagBoots.On,
            },
            new Kind
            {
                Name = "lamp", Upper = "PRF_HUD_Fuel_Container", Lower = "PRF_HUD_O2Bar_Container", Picture = "lamp", Extra = "lamp_beam", Side = 1f, Mirror = true,
                // The HUD's yellow (its bars, the grapple's reticle in range: 1, 0.764, 0).
                Lit = new Color(1f, 0.764f, 0f, 0.9f),
                There = () => true, On = () => VrShipLight.LampOn,
            },
        };

        private const string WarningName = "Critical Image";
        // Off the labels, the warnings, the globe, the bars and each other.
        private const float Gap = 8f;
        private const float Every = 0.25f;

        private static float nextTry;
        private static Component lastHud;
        private static int tries;

        private Kind kind;
        private RectTransform upper, lower, place;
        private TextMeshProUGUI upperLabel, lowerLabel;
        private Image picture, extra;
        private readonly List<RectTransform> warnings = new List<RectTransform>();
        private readonly Vector3[] corners = new Vector3[4];
        private RectTransform screen;
        private float next;
        private bool shown, lit;
        private int logged = -1;

        // From the postfix on VelocityUIController.Update: the pictures once for this HUD. The bars are looked for from
        // the speed's display upwards, in the nearest thing that holds both.
        public static void Ensure(Component hud)
        {
            if (hud == null || Time.unscaledTime < nextTry) return;
            if (tries >= 20 && hud != lastHud) tries = 0;
            lastHud = hud;
            if (tries >= 20) return;
            var missing = false;
            foreach (var kind in Kinds) missing |= kind.Sign == null && kind.There();
            // Every shift builds the HUD anew: the count is for one HUD (review of 0.35.0: after 20 shifts no signs).
            if (!missing)
            {
                tries = 0;
                return;
            }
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
                if (warning != null) sign.warnings.Add(warning);
            }
            var canvas = holder.GetComponentInParent<Canvas>();
            sign.screen = canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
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
                if (shown) Show(false, false);
                return;
            }
            var on = kind.On();
            if (!shown || lit != on) Show(true, on);
            var where = VrSettings.SignPlace.Value;
            if (Time.unscaledTime < next && (int)where == logged) return;
            next = Time.unscaledTime + Every;
            var holder = place.parent;
            var side = kind.Side;
            // The bars' rows: the lowest and the highest of their corners, and how far out their labels reach (all
            // reaches times the side, so the larger is the further out).
            float bottom = float.MaxValue, top = float.MinValue, labels = float.MinValue, warningsTo = float.MinValue;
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
            labels = Mathf.Max(labels, Mathf.Max(Reach(upperLabel, holder, side), Reach(lowerLabel, holder, side)));
            // The warnings of running low, shown or not: how far out they reach.
            foreach (var rect in warnings)
            {
                if (rect == null) continue;
                rect.GetWorldCorners(corners);
                foreach (var corner in corners) warningsTo = Mathf.Max(warningsTo, holder.InverseTransformPoint(corner).x * side);
            }
            // The screen's middle, and the flight globe on it (a share of the visor, which shows the whole screen).
            var middle = 0f;
            float globeAt = 0f, globeHeight = 0f, globeRadius = 0f;
            if (screen != null)
            {
                var all = screen.rect;
                middle = holder.InverseTransformPoint(screen.TransformPoint(all.center)).x;
                var center = holder.InverseTransformPoint(screen.TransformPoint(all.center + new Vector2(VrSettings.FlightGlobeX.Value * all.width, VrSettings.FlightGlobeY.Value * all.height)));
                var rim = holder.InverseTransformPoint(screen.TransformPoint(all.center + new Vector2(VrSettings.FlightGlobeX.Value * all.width, (VrSettings.FlightGlobeY.Value + VrSettings.FlightGlobeSize.Value) * all.height)));
                globeAt = center.x * side;
                globeHeight = center.y;
                globeRadius = Mathf.Abs(rim.y - center.y);
            }
            var length = Mathf.Max(top - bottom, 0f);
            Vector3 spot;
            if (where == HudSigns.Place.Mitte) spot = HudSigns.Middle(middle, top, length, Gap, side);
            else
            {
                var reach = HudSigns.PastGlobe(Mathf.Max(labels, warningsTo), length, Gap, globeAt, globeHeight - (top + bottom) * 0.5f, globeRadius);
                spot = HudSigns.Spot(reach * side, bottom, top, Gap, side);
            }
            place.sizeDelta = new Vector2(spot.z, spot.z);
            place.localScale = new Vector3(kind.Mirror ? -1f : 1f, 1f, 1f);
            place.localPosition = new Vector3(spot.x, spot.y, 0f);
            if (logged == (int)where) return;
            logged = (int)where;
            Plugin.Log.LogInfo($"HUD signs: the {kind.Name}' picture ({where}) {spot.z:0.#} square at ({spot.x:0.#}, {spot.y:0.#}) in '{VrUtil.Path(holder)}'; the labels reach to {labels * side:0.#} ('{(upperLabel != null ? upperLabel.text : "none")}', '{(lowerLabel != null ? lowerLabel.text : "none")}'), the {warnings.Count} warnings of running low to {(warningsTo > float.MinValue ? (warningsTo * side).ToString("0.#") : "nowhere")}, the screen's middle at {middle:0.#}, the flight globe at ({globeAt * side:0.#}, {globeHeight:0.#}) with a radius of {globeRadius:0.#}");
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
            if (kind != null && kind.Sign == this) kind.Sign = null;
        }

        private static void Release()
        {
            foreach (var kind in Kinds)
            {
                if (kind.Sign != null) Destroy(kind.Sign.gameObject);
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
        // Where the pictures go (Steuerung/PiktogrammPosition).
        public enum Place { Unten, Mitte }

        // In the bars' rows: the picture's middle (x, y) and its side's length (z). As high as both bars together,
        // right beyond `end`, the outer end of what lies beside the bars there.
        internal static Vector3 Spot(float end, float barsBottom, float barsTop, float gap, float side)
        {
            var length = Mathf.Max(barsTop - barsBottom, 0f);
            return new Vector3(end + side * (gap + length * 0.5f), (barsTop + barsBottom) * 0.5f, length);
        }

        // How far out (times the side) the picture's inner neighbour reaches, the flight globe counted in where the
        // picture would lie on it: `reach` is where labels and warnings end, the globe's middle is at `globeAt` (times
        // the side) and `globeOff` above the rows' middle.
        internal static float PastGlobe(float reach, float length, float gap, float globeAt, float globeOff, float globeRadius)
        {
            if (globeRadius <= 0f || Mathf.Abs(globeOff) >= globeRadius + length * 0.5f) return reach;
            var from = reach + gap;
            var onIt = from < globeAt + globeRadius + gap && from + length > globeAt - globeRadius - gap;
            return onIt ? globeAt + globeRadius : reach;
        }

        // In the middle: side by side about the screen's middle, right above the bars.
        internal static Vector3 Middle(float middle, float barsTop, float length, float gap, float side) =>
            new Vector3(middle + side * (gap + length) * 0.5f, barsTop + gap + length * 0.5f, length);
    }
}
