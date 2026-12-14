using System.Collections.Generic;
using BBI.Unity.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipbreakerVR
{
    // Raik (2026-12-14): a pictogram in the HUD that tells whether the magnetic boots are on. Right beside the fuel's
    // and the oxygen's bars (the lower middle of the HUD, their labels to their right), as high as both together, in a
    // square: a boot seen from the side on its sole plate. It is always there while VR runs and the boots are in the
    // game (the option Magnetstiefel): off, the boot alone and grey; on, in the light blue of the grapple's beam with
    // short wavy lines under the sole, at right angles to it.
    //
    // The two bars are 'PRF_HUD_Fuel_Container' and 'PRF_HUD_O2Bar_Container' of the game's HUD ('PRF_HUD_Primary',
    // read from its bundle): 141 x 22 each, in two rows 30 apart, each with its label 10 to the right in a rect 105
    // wide, and 115 to the right its warning of running low ('Critical Image', 110 wide), which shows below a fifth. The
    // labels are short ("TBST", "O2"; some 60 at the most in German), so the picture goes right behind the longer of
    // the two as it is written, and the warnings move to the right as far as they would lie on it. The picture is a
    // child of what holds both rows ('Bottom Center Container', under the group the HUD fades its lower part with),
    // placed from the bars' corners, so it follows the game's own layout. Two white pictures drawn by
    // tools/draw-boots.py (Icons/boots.png, Icons/boots_field.png), tinted here.
    internal sealed class VrHudBoots : MonoBehaviour
    {
        static VrHudBoots() => VrSession.OnUnload("HUD boots", Release);

        private const string FuelName = "PRF_HUD_Fuel_Container";
        private const string OxygenName = "PRF_HUD_O2Bar_Container";
        private const string WarningName = "Critical Image";
        // Off the labels, and the warnings off the picture.
        private const float Gap = 8f;
        private const float Every = 0.25f;
        private static readonly Color Off = new Color(0.62f, 0.64f, 0.67f, 0.5f);
        private static readonly Color Lit = new Color(0.35f, 0.8f, 1f, 0.9f);

        private static VrHudBoots instance;
        private static float nextTry;
        private static int tries;

        private RectTransform fuel, oxygen, place;
        private TextMeshProUGUI fuelLabel, oxygenLabel;
        private Image boot, field;
        private readonly List<(RectTransform rect, Vector2 home)> warnings = new List<(RectTransform, Vector2)>();
        private readonly Vector3[] corners = new Vector3[4];
        private float next;
        private float moved;
        private bool shown, lit, logged;

        // From the postfix on VelocityUIController.Update: the picture once for this HUD. The bars are looked for from
        // the speed's display upwards, in the nearest thing that holds both.
        public static void Ensure(Component hud)
        {
            if (instance != null || hud == null || !VrSettings.MagBoots.Value || Time.unscaledTime < nextTry || tries >= 20) return;
            nextTry = Time.unscaledTime + 1f;
            tries++;
            RectTransform fuel = null, oxygen = null;
            for (var t = hud.transform; t != null && (fuel == null || oxygen == null); t = t.parent)
            {
                fuel = oxygen = null;
                foreach (var rect in t.GetComponentsInChildren<RectTransform>(true))
                {
                    if (fuel == null && rect.name.StartsWith(FuelName)) fuel = rect;
                    else if (oxygen == null && rect.name.StartsWith(OxygenName)) oxygen = rect;
                }
            }
            var holder = fuel != null && oxygen != null ? Shared(fuel, oxygen) : null;
            var bootSprite = holder != null ? Picture("boots") : null;
            var fieldSprite = holder != null ? Picture("boots_field") : null;
            if (holder == null || bootSprite == null || fieldSprite == null)
            {
                if (tries == 20) Plugin.Log.LogWarning($"HUD boots: no place for the boots' picture ({(fuel == null ? "no fuel bar" : oxygen == null ? "no oxygen bar" : holder == null ? "the bars share no parent" : "its pictures did not load")}), looked from '{VrUtil.Path(hud.transform)}'");
                return;
            }
            var root = new GameObject("ShipbreakerVR boots", typeof(RectTransform), typeof(LayoutElement));
            root.layer = holder.gameObject.layer;
            root.GetComponent<LayoutElement>().ignoreLayout = true;
            var place = (RectTransform)root.transform;
            place.SetParent(holder, false);
            place.anchorMin = place.anchorMax = place.pivot = new Vector2(0.5f, 0.5f);
            instance = root.AddComponent<VrHudBoots>();
            instance.fuel = fuel;
            instance.oxygen = oxygen;
            instance.place = place;
            instance.fuelLabel = Label(fuel);
            instance.oxygenLabel = Label(oxygen);
            instance.boot = Layer(place, "boot", bootSprite);
            instance.field = Layer(place, "field", fieldSprite);
            foreach (var bar in new[] { fuel, oxygen })
            {
                var warning = bar.Find(WarningName) as RectTransform;
                if (warning != null) instance.warnings.Add((warning, warning.anchoredPosition));
            }
            instance.Show(false, false);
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
            var on = VrXr.IsRunning && VrSettings.MagBoots.Value;
            if (fuel == null || oxygen == null) { Destroy(gameObject); return; }
            if (!on)
            {
                if (shown) { Show(false, false); Warnings(0f); }
                return;
            }
            if (!shown || lit != VrMagBoots.On) Show(true, VrMagBoots.On);
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Every;
            var holder = place.parent;
            // The bars' rows: the lowest and the highest of their corners, and where their labels end.
            float bottom = float.MaxValue, top = float.MinValue, labels = float.MinValue, warningsAt = float.MaxValue;
            foreach (var bar in new[] { fuel, oxygen })
            {
                bar.GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var local = holder.InverseTransformPoint(corner);
                    bottom = Mathf.Min(bottom, local.y);
                    top = Mathf.Max(top, local.y);
                    labels = Mathf.Max(labels, local.x);
                }
            }
            labels = Mathf.Max(labels, Mathf.Max(End(fuelLabel, holder), End(oxygenLabel, holder)));
            var spot = HudBoots.Spot(labels, bottom, top, Gap);
            place.sizeDelta = new Vector2(spot.z, spot.z);
            place.localPosition = new Vector3(spot.x, spot.y, 0f);
            // The warnings of running low, where the game has them, and as far to the right as the picture needs.
            foreach (var (rect, home) in warnings)
            {
                if (rect == null) continue;
                rect.GetWorldCorners(corners);
                warningsAt = Mathf.Min(warningsAt, holder.InverseTransformPoint(corners[0]).x - (rect.anchoredPosition.x - home.x));
            }
            var room = warningsAt < float.MaxValue ? HudBoots.Room(spot.x + spot.z * 0.5f, warningsAt, Gap) : 0f;
            Warnings(room);
            if (logged) return;
            logged = true;
            Plugin.Log.LogInfo($"HUD boots: the picture {spot.z:0.#} square at ({spot.x:0.#}, {spot.y:0.#}) in '{VrUtil.Path(holder)}', behind the labels ending at {labels:0.#} ('{(fuelLabel != null ? fuelLabel.text : "none")}', '{(oxygenLabel != null ? oxygenLabel.text : "none")}'); the {warnings.Count} warnings of running low, from {(warningsAt < float.MaxValue ? warningsAt.ToString("0.#") : "nowhere")}, moved {room:0.#} to the right");
        }

        // Where a label's writing ends, in the holder's space: its text as it is laid out, else its rect's start and the
        // width the text asks for.
        private float End(TextMeshProUGUI label, Transform holder)
        {
            if (label == null || !label.gameObject.activeInHierarchy || string.IsNullOrEmpty(label.text)) return float.MinValue;
            var rect = label.rectTransform.rect;
            var written = label.textInfo != null && label.textInfo.characterCount > 0 && label.textBounds.size.x > 0f;
            var end = written ? label.textBounds.max.x : rect.xMin + label.preferredWidth;
            return holder.InverseTransformPoint(label.transform.TransformPoint(new Vector3(end, rect.center.y, 0f))).x;
        }

        private void Show(bool on, bool boots)
        {
            shown = on;
            lit = boots;
            boot.enabled = on;
            field.enabled = on && boots;
            var color = boots ? Lit : Off;
            boot.color = color;
            field.color = color;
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
                using (var stream = typeof(VrHudBoots).Assembly.GetManifestResourceStream("Icons/" + name + ".png"))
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
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning($"HUD boots: the picture '{name}' did not load: {e.Message}");
            }
            if (sprite != null) Pictures[name] = sprite;
            return sprite;
        }

        private void OnDestroy()
        {
            Warnings(0f);
            if (instance == this) instance = null;
        }

        private static void Release()
        {
            if (instance != null) { instance.Warnings(0f); Destroy(instance.gameObject); }
            instance = null;
            foreach (var sprite in Pictures.Values)
                if (sprite != null) { Destroy(sprite.texture); Destroy(sprite); }
            Pictures.Clear();
            tries = 0;
            nextTry = 0f;
        }
    }

    // The picture's place in the HUD, by the numbers alone (tested).
    internal static class HudBoots
    {
        // The picture's place: its middle (x, y) and its side (z). As high as both bars together, right behind their
        // labels.
        internal static Vector3 Spot(float labelsEnd, float barsBottom, float barsTop, float gap)
        {
            var side = Mathf.Max(barsTop - barsBottom, 0f);
            return new Vector3(labelsEnd + gap + side * 0.5f, (barsTop + barsBottom) * 0.5f, side);
        }

        // How far the warnings of running low go to the right, so that they stay off the picture.
        internal static float Room(float pictureEnd, float warningsStart, float gap) => Mathf.Max(pictureEnd + gap - warningsStart, 0f);
    }
}
