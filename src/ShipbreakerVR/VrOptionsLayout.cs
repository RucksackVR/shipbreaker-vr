using System.Collections.Generic;
using BBI.Unity.Game;
using BBI.Unity.Game.UI.Config.Controllers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipbreakerVR
{
    // The options screen while one of the mod's menus is open (Raik, 2026-12-16: "the options clearer; just now it is
    // all too small and unhandy. In the VR options or the shoot tools the main menu on the left can go, and the menu
    // with its tabs can be wider, so there is more room. Below the menu a Back button, to be pressed with the laser
    // pointer too"): the screen's 'Group' (tabs, list, prompts) fills the whole canvas, drawn Scale times as large, on
    // a dark ground; what else the main or pause menu shows goes out of sight; and a Back button stands at its lower
    // left. Closed, everything is the game's again, as it is for the game's own options.
    //
    // 'Group' is the child of the screen's view, not the view itself: Doozy moves and scales the view when it shows and
    // hides it and would put it back. Its children's layout (a vertical one that sets their width but not their height)
    // is the game's; only the list's height is given here, what the tabs and the prompts leave.
    internal static class VrOptionsLayout
    {
        internal const float Scale = 1.25f;
        // In the canvas's units (1920 x 1080).
        private const float SideMargin = 24f;
        private const float EdgeMargin = 16f;
        // Within the group.
        private const float MostTabWidth = 316f;
        private static readonly Vector2 BackSize = new Vector2(250f, 42f);
        private static readonly Color Ground = new Color(0.02f, 0.025f, 0.035f, 0.9f);
        internal static readonly Color Yellow = new Color(0.906f, 0.729f, 0.161f, 1f);
        internal static readonly Color Quiet = new Color(0.16f, 0.17f, 0.19f, 0.95f);

        // What goes out of sight, by name under the screen's canvas: the main menu's buttons, title, news and profile, the
        // pause menu's buttons, header and shift.
        private static readonly HashSet<string> Others = new HashSet<string>
        {
            "Button Container", "Logo", "Version and Update Containers", "Game Update Section", "Profile Info Container",
            "Pause Menu Button Container", "PRF_Hab_Header", "Pause Screen Content",
        };

        private struct Shape
        {
            public Vector2 AnchorMin, AnchorMax, Pivot, Position, Size;
            public Vector3 Scale;

            public static Shape Of(RectTransform rect) => new Shape
            {
                AnchorMin = rect.anchorMin, AnchorMax = rect.anchorMax, Pivot = rect.pivot, Position = rect.anchoredPosition, Size = rect.sizeDelta, Scale = rect.localScale,
            };

            public void To(RectTransform rect)
            {
                rect.anchorMin = AnchorMin;
                rect.anchorMax = AnchorMax;
                rect.pivot = Pivot;
                rect.localScale = Scale;
                rect.sizeDelta = Size;
                rect.anchoredPosition = Position;
            }
        }

        private struct Hidden
        {
            public CanvasGroup Group;
            public float Alpha;
            public bool Blocks;
        }

        private static UnifiedOptionsScreen shown;
        private static RectTransform group, body, prompts, canvas;
        private static Shape groupWas;
        private static Vector2 bodyWas;
        private static GameObject ground, back;
        private static TextMeshProUGUI style;
        private static readonly List<Hidden> hidden = new List<Hidden>();
        private static int logs;

        // The part of the screen the laser pointers work on: its tabs, lists and prompts.
        public static Transform Area(UnifiedOptionsScreen unified) => unified.transform.parent != null ? unified.transform.parent : unified.transform;

        // From the screen's OnEnable: sizes only. Unity lets nothing be hung under a part that is just being switched on,
        // so the ground and the Back button come with the next Update.
        public static void Show(UnifiedOptionsScreen unified, GenericTab[] tabs)
        {
            Hide();
            group = unified.transform.parent as RectTransform;
            body = group != null ? group.Find("Options Body Container") as RectTransform : null;
            var row = group != null ? group.Find("Tab Navigation Row") as RectTransform : null;
            prompts = group != null ? group.Find("Control Prompt Row") as RectTransform : null;
            canvas = group != null ? RootOf(group) : null;
            if (group == null || body == null || row == null || prompts == null || canvas == null || canvas.rect.width < 100f)
            {
                if (logs++ < 5) Plugin.Log.LogWarning($"Options layout: '{VrUtil.Path(unified.transform)}' is not built as expected, it stays the game's size");
                group = null;
                return;
            }
            shown = unified;
            groupWas = Shape.Of(group);
            bodyWas = body.sizeDelta;
            style = tabs.Length > 0 && tabs[0] != null ? tabs[0].GetComponentInChildren<TextMeshProUGUI>(true) : null;
            var size = OptionsMath.GroupSize(canvas.rect.size, SideMargin, EdgeMargin, Scale);
            group.anchorMin = group.anchorMax = group.pivot = new Vector2(0.5f, 0.5f);
            group.localScale = new Vector3(Scale, Scale, 1f);
            group.sizeDelta = size;
            body.sizeDelta = new Vector2(body.sizeDelta.x, Mathf.Max(size.y - row.sizeDelta.y - prompts.sizeDelta.y, 200f));
            // The tabs in one row, whatever their number; the arrows beside them are 50 wide, all 5 apart.
            var width = OptionsMath.TabWidth(size.x, tabs.Length, MostTabWidth);
            foreach (var tab in tabs)
            {
                if (tab == null) continue;
                var rect = (RectTransform)tab.transform;
                rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            }
            HideOthers();
            Centre();
            LayoutRebuilder.MarkLayoutForRebuild(group);
            if (logs++ < 10)
                Plugin.Log.LogInfo($"Options layout: '{VrUtil.Path(group)}' {size.x:0} x {size.y:0} at {Scale:0.00} on a canvas of {canvas.rect.width:0} x {canvas.rect.height:0}, the list {body.sizeDelta.y:0} high, {tabs.Length} tabs {width:0} wide, {hidden.Count} other part(s) hidden");
        }

        public static void Hide()
        {
            foreach (var other in hidden)
            {
                if (other.Group == null) continue;
                other.Group.alpha = other.Alpha;
                other.Group.blocksRaycasts = other.Blocks;
            }
            hidden.Clear();
            if (ground != null) Object.Destroy(ground);
            if (back != null) Object.Destroy(back);
            ground = back = null;
            if (shown != null && group != null)
            {
                groupWas.To(group);
                if (body != null) body.sizeDelta = bodyWas;
            }
            shown = null;
            group = body = prompts = canvas = null;
        }

        // Each frame: the group stays in the canvas's middle, wherever the view around it is while it shows.
        public static void Update()
        {
            if (shown == null || group == null) return;
            if (ground == null) MakeGround();
            if (back == null) MakeBack();
            foreach (var other in hidden)
                if (other.Group != null && other.Group.alpha != 0f) other.Group.alpha = 0f;
            Centre();
        }

        // The outermost canvas. (Canvas.rootCanvas is not right yet while the screen is being switched on.)
        private static RectTransform RootOf(Transform from)
        {
            Transform root = null;
            for (var t = from; t != null; t = t.parent)
                if (t.GetComponent<Canvas>() != null) root = t;
            return root as RectTransform;
        }

        private static void Centre()
        {
            var parent = group.parent as RectTransform;
            if (parent == null || canvas == null) return;
            var scale = parent.lossyScale;
            var of = canvas.lossyScale;
            // Not while the view grows out of nothing: from next to no size the place cannot be told.
            if (Mathf.Abs(scale.x) < 0.05f * Mathf.Abs(of.x) || Mathf.Abs(scale.y) < 0.05f * Mathf.Abs(of.y)) return;
            // Anchored to the parent's middle.
            var at = (Vector2)parent.InverseTransformPoint(canvas.TransformPoint(canvas.rect.center)) - parent.rect.center;
            if ((group.anchoredPosition - at).sqrMagnitude > 0.01f) group.anchoredPosition = at;
        }

        private static void MakeGround()
        {
            ground = new GameObject("ShipbreakerVR Options Ground", typeof(RectTransform), typeof(Image), typeof(LayoutElement)) { layer = group.gameObject.layer };
            ground.GetComponent<LayoutElement>().ignoreLayout = true;
            var rect = (RectTransform)ground.transform;
            rect.SetParent(group, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-30f, -30f);
            rect.offsetMax = new Vector2(30f, 30f);
            var image = ground.GetComponent<Image>();
            image.color = Ground;
            image.raycastTarget = false;
        }

        private static void MakeBack()
        {
            back = Button(prompts, "ShipbreakerVR Options Back", VrOptions.L("< BACK", "< ZURÜCK"), style, 24f, TextAlignmentOptions.Center, shown.TryGoBack, out _);
            back.AddComponent<LayoutElement>().ignoreLayout = true;
            var rect = (RectTransform)back.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = BackSize;
            rect.anchoredPosition = new Vector2(45f, -2f);
            // Beside it, in VR, what the controllers do here (VrMenuPointer).
            if (!VrXr.IsRunning) return;
            var keys = new GameObject("Keys", typeof(RectTransform)) { layer = back.layer };
            var at = (RectTransform)keys.transform;
            at.SetParent(back.transform, false);
            at.anchorMin = new Vector2(1f, 0f);
            at.anchorMax = new Vector2(1f, 1f);
            at.pivot = new Vector2(0f, 0.5f);
            at.sizeDelta = new Vector2(600f, 0f);
            at.anchoredPosition = new Vector2(24f, 0f);
            var text = keys.AddComponent<TextMeshProUGUI>();
            if (style != null)
            {
                text.font = style.font;
                text.fontSharedMaterial = style.fontSharedMaterial;
            }
            text.text = VrOptions.L("Trigger or A: select   B: back   Grips: next tab", "Trigger oder A: wählen   B: zurück   Griffe: Reiter");
            text.fontSize = 17f;
            text.color = new Color(1f, 1f, 1f, 0.6f);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.enableWordWrapping = false;
            text.raycastTarget = false;
        }

        // A plain button of the mod's: a dark plate with a name, worked by mouse and laser pointer, passed over by keys.
        internal static GameObject Button(Transform parent, string name, string label, TextMeshProUGUI style, float size, TextAlignmentOptions alignment, UnityEngine.Events.UnityAction run, out TextMeshProUGUI text)
        {
            var made = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)) { layer = parent.gameObject.layer };
            made.transform.SetParent(parent, false);
            var plate = made.GetComponent<Image>();
            plate.color = Quiet;
            var button = made.GetComponent<Button>();
            button.targetGraphic = plate;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(run);
            var word = new GameObject("Text", typeof(RectTransform)) { layer = parent.gameObject.layer };
            var rect = (RectTransform)word.transform;
            rect.SetParent(made.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(12f, 2f);
            rect.offsetMax = new Vector2(-8f, -2f);
            text = word.AddComponent<TextMeshProUGUI>();
            if (style != null)
            {
                text.font = style.font;
                text.fontSharedMaterial = style.fontSharedMaterial;
            }
            text.text = label;
            text.color = Color.white;
            text.alignment = alignment;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.enableAutoSizing = true;
            text.fontSizeMax = size;
            text.fontSizeMin = size * 0.65f;
            text.raycastTarget = false;
            return made;
        }

        // A part without a canvas group gets one, which stays with it at full strength afterwards.
        private static void HideOthers()
        {
            foreach (var part in canvas.GetComponentsInChildren<RectTransform>(true))
            {
                if (!Others.Contains(part.name) || part.IsChildOf(group) || group.IsChildOf(part)) continue;
                var fade = part.GetComponent<CanvasGroup>();
                if (fade == null) fade = part.gameObject.AddComponent<CanvasGroup>();
                hidden.Add(new Hidden { Group = fade, Alpha = fade.alpha, Blocks = fade.blocksRaycasts });
                fade.alpha = 0f;
                fade.blocksRaycasts = false;
            }
        }
    }

    // A tab's chapters, the sub-headings of its list, as a column of buttons on the list's left: a press goes to the
    // chapter, and the one in view is lit. Only where there are at least two.
    internal class VrOptionsChapters : MonoBehaviour
    {
        private const float Width = 245f;
        private const float Between = 30f;
        private const float Tall = 46f;
        private const float Gap = 8f;

        private readonly List<(RectTransform Row, Image Plate, TextMeshProUGUI Text)> chapters = new List<(RectTransform, Image, TextMeshProUGUI)>();
        private ScrollRect scroll;
        private int lit = -1;
        // The chapter pressed last and how far the list was scrolled then: near the list's end a chapter cannot come up
        // to the top, and stays lit until the list moves on.
        private int chosen = -1;
        private float chosenAt;

        public static void Add(Transform view, Transform list, TextMeshProUGUI style)
        {
            var found = VrOptions.Chapters(list);
            var scroll = view.GetComponentInChildren<ScrollRect>(true);
            if (found.Count < 2 || scroll == null || scroll.viewport == null) return;
            scroll.viewport.offsetMin += new Vector2(Width + Between, 0f);
            var column = view.gameObject.AddComponent<VrOptionsChapters>();
            column.scroll = scroll;
            for (var i = 0; i < found.Count; i++)
            {
                var at = i;
                var made = VrOptionsLayout.Button(view, "ShipbreakerVR Chapter " + i, found[i].Name, style, style != null ? style.fontSize * 0.95f : 22f, TextAlignmentOptions.MidlineLeft, () => column.Go(at), out var text);
                var rect = (RectTransform)made.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(Width, Tall);
                rect.anchoredPosition = new Vector2(0f, -i * (Tall + Gap));
                column.chapters.Add((found[i].Row, made.GetComponent<Image>(), text));
            }
        }

        private static float Top(RectTransform row) => OptionsMath.TopOf(row.anchoredPosition.y, row.rect.height, row.pivot.y);

        private void Go(int chapter)
        {
            var content = scroll.content;
            var row = chapters[chapter].Row;
            var most = Mathf.Max(content.rect.height - scroll.viewport.rect.height, 0f);
            scroll.velocity = Vector2.zero;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(Top(row), 0f, most));
            chosen = chapter;
            chosenAt = content.anchoredPosition.y;
            // The selection along, so the stick goes on from there.
            for (var i = row.GetSiblingIndex() + 1; i < row.parent.childCount; i++)
            {
                var entry = row.parent.GetChild(i).GetComponent<OptionEntry>();
                if (entry == null || VrOptions.IsHeading(entry)) continue;
                VrMenuPointer.Select(entry);
                break;
            }
        }

        private void LateUpdate()
        {
            if (scroll == null || scroll.content == null) return;
            var at = scroll.content.anchoredPosition.y;
            if (chosen >= 0 && Mathf.Abs(at - chosenAt) > 2f) chosen = -1;
            var now = chosen;
            if (now < 0)
            {
                now = 0;
                for (var i = 0; i < chapters.Count; i++)
                    if (chapters[i].Row != null && Top(chapters[i].Row) <= at + 40f) now = i;
            }
            if (now == lit) return;
            lit = now;
            for (var i = 0; i < chapters.Count; i++)
            {
                chapters[i].Plate.color = i == lit ? VrOptionsLayout.Yellow : VrOptionsLayout.Quiet;
                chapters[i].Text.color = i == lit ? Color.black : Color.white;
            }
        }
    }

    // The arithmetic of the options' layout and of the laser pointers on it, apart from the engine for the tests.
    internal static class OptionsMath
    {
        // The group's size in its own units on a canvas of that size, drawn `scale` times as large within the margins.
        internal static Vector2 GroupSize(Vector2 canvas, float side, float edge, float scale) =>
            new Vector2((canvas.x - 2f * side) / scale, (canvas.y - 2f * edge) / scale);

        // The laser pointers (VrMenuPointer):
        // Smoothing as the hands' (VrToolSteady.HandSmoothing, 0 to 100), on top of it.
        private const float Smooth = 20f;
        private const float SmoothHeld = 35f;
        // While the trigger is pulled (from PullFrom of its travel, in full from PullFull on) or A is down, so that pressing
        // does not carry the beam off what it was on (Raik, 2026-12-28).
        private const float SmoothPressed = 60f;
        private const float PullFrom = 0.05f;
        private const float PullFull = 0.35f;

        // How strongly the beam is smoothed by how far the trigger is pulled. What is drawn along (slider, bar) is steadied
        // less, or it would drag behind the hand.
        internal static float Steadiness(float pull, bool draws) =>
            draws ? SmoothHeld : Mathf.Lerp(Smooth, SmoothPressed, Mathf.InverseLerp(PullFrom, PullFull, pull));

        // What two areas have in common; without a size where they have nothing.
        internal static Rect Shared(Rect a, Rect b)
        {
            var x = Mathf.Max(a.xMin, b.xMin);
            var y = Mathf.Max(a.yMin, b.yMin);
            return new Rect(x, y, Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - x), Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - y));
        }

        // How wide each of that many tabs may be in a row with an arrow of 50 at either end, all 5 apart.
        internal static float TabWidth(float row, int tabs, float most) =>
            tabs <= 0 ? most : Mathf.Min(most, (row - 2f * 50f - 5f * (tabs + 1)) / tabs);

        // How far below the list's top a row begins, from its place hung from that top.
        internal static float TopOf(float anchoredY, float height, float pivot) => -anchoredY - height * (1f - pivot);

        // Where a ray from `from` along `way`, both in the menu's own frame (it spans -0.5 to 0.5 across and up, at z 0),
        // meets the menu: 0 to 1 from its lower left, `along` times `way` away. False beside it by more than `beyond`,
        // behind the ray or along it.
        internal static bool OnMenu(Vector3 from, Vector3 way, float beyond, out Vector2 at, out float along)
        {
            at = Vector2.zero;
            along = 0f;
            if (Mathf.Abs(way.z) < 1e-6f) return false;
            along = -from.z / way.z;
            if (along <= 0f) return false;
            at = new Vector2(from.x + way.x * along + 0.5f, from.y + way.y * along + 0.5f);
            return at.x >= -beyond && at.x <= 1f + beyond && at.y >= -beyond && at.y <= 1f + beyond;
        }

        // A scroll bar's value with its handle's middle held at `y`: the bar from `low`, `length` long, its handle
        // `handle`; 1 at the top.
        internal static float BarValue(float y, float low, float length, float handle)
        {
            var way = length - handle;
            return way <= 1e-3f ? 1f : Mathf.Clamp01((y - low - handle * 0.5f) / way);
        }
    }
}
