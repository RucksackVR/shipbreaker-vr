using System.Collections.Generic;
using BBI.Unity.Game;
using BBI.Unity.Game.UI.Config.Controllers;
using Doozy.Engine.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ShipbreakerVR
{
    // Laser pointers for the options (Raik, 2026-12-16: "in the options we take over the laser pointers from the
    // campaign's screen and make the whole of it workable by hand"): while an options screen is open in VR, the game's
    // or the mod's, each controller shows as the pen of the contract's desk (VrDeskKeyboard) with a beam to the menu.
    // - The row pointed at is selected, so its hint shows. The trigger of that hand presses what its beam is on, A the
    //   same for the right hand: a switch goes over, a list to its next choice (its arrows either way), a tab or a
    //   chapter opens, a slider and the scroll bar are held and drawn along.
    // - A beside the menu still is the game's Confirm on the selected row, the left stick still goes from row to row; B
    //   goes back, as everywhere in the menus. The grips switch the tabs here, as the triggers do in the other menus.
    // - The beams go as the controller itself points, about along its buttons' face, the same for everyone (Raik, the same
    //   evening: "just now a bit too steep, tipped too far down; I would rather have that standardized than adjustable
    //   for ever"): first they had the hands' tilt too (Steuerung/HandNeigung), 22 degrees down with him.
    // - The beams are smoothed a little, more while something is held ("so one does not tremble about and hits more
    //   easily").
    //
    // The menu is a picture on a quad (VrUi), so there is no ray into the game's UI: where the beam meets the quad gives
    // a spot on the canvas, which fills that picture, and of the game's own controls there (every active Selectable) the
    // smallest one under that spot is it. A press on a button is the mouse's click event on it. Slider and bar are set by
    // hand, as their own dragging asks the mouse's place on the window. Pen, beam and spot are ribbons facing the head,
    // drawn over the menu in its own pass (Draw), since the menu lies over everything in the room.
    internal static class VrMenuPointer
    {
        static VrMenuPointer() => VrSession.OnUnload("menu pointers", Release);

        // Smoothing as the hands' (VrToolSteady.HandSmoothing, 0 to 100), on top of it.
        private const float Smooth = 20f;
        private const float SmoothHeld = 35f;
        // After the stick moved the selection a pointer at rest leaves it alone until it has turned this far (degrees).
        private const float Wakes = 1.5f;
        private const float StickMoves = 0.3f;
        // How far beside the menu the beam still ends on it, as a share of its size.
        private const float Beyond = 0.02f;
        // The scroll bar takes a press this far to its left as well, in the canvas's units; to its right nothing is.
        private const float BarReach = 14f;

        // In meters: the pen as at the desk (VrDeskKeyboard), the beam when it meets nothing, its width, the spot.
        private const float PenBack = 0.11f;
        private const float PenAhead = 0.035f;
        private const float PenTip = 0.03f;
        private const float PenRadius = 0.0065f;
        private const float BeamFree = 1.2f;
        private const float BeamWidth = 0.005f;
        private const float SpotRadius = 0.011f;
        private static readonly Color PenColor = new Color(0.3f, 0.31f, 0.33f, 1f);
        private static readonly Color BeamColor = new Color(0.2f, 0.8f, 1f, 0.85f);
        private static readonly Color SpotColor = new Color(0.75f, 0.95f, 1f, 1f);
        private static readonly Color SpotOn = new Color(1f, 0.764f, 0f, 1f);

        private enum Kind { None, Press, Slide, Scroll }

        private class Pointer
        {
            public VrInput.Hand Hand;
            public bool Tracked;
            public bool Placed;
            // In tracking space.
            public Vector3 At;
            public Quaternion Turn = Quaternion.identity;
            public bool OnMenu;
            public Vector2 Spot;
            public Selectable Target;
            public Kind Does;
            // Left alone by the stick: no selecting until it turns away from here.
            public bool Rests;
            public Quaternion RestsAt;
            // What it holds, by which button, and how far off the handle's middle it took the bar.
            public Kind Holds;
            public Selectable Held;
            public bool HeldByA;
            public float GrabOff;
            public Mesh Mesh;
        }

        private static readonly Pointer Left = new Pointer { Hand = VrInput.Left };
        private static readonly Pointer Right = new Pointer { Hand = VrInput.Right };
        private static readonly Pointer[] Both = { Left, Right };
        // The hand that pointed or pressed last: only its beam selects.
        private static Pointer active = Right;

        private static Selectable[] found = new Selectable[256];
        private static readonly AccessTools.FieldRef<OptionEntry, UIButton> RowButton = AccessTools.FieldRefAccess<OptionEntry, UIButton>("m_BackgroundButton");
        private static readonly AccessTools.FieldRef<UnifiedOptionsScreen, bool> Locked = AccessTools.FieldRefAccess<UnifiedOptionsScreen, bool>("mLockedByPrompt");

        private static Material material;
        private static int builtFrame = -1;
        private static int updatedFrame = -1;
        private static int logs;

        // The pointers are shown and work the menu.
        public static bool Active { get; private set; }

        // A slider or the bar is held.
        public static bool Dragging => Left.Holds != Kind.None || Right.Holds != Kind.None;

        // For VrMenuInput. A presses what the right beam is on instead of the selected row, and stays the pointer's until
        // it is let go: the press that closed the options must not confirm in the menu behind them. As it was at the
        // frame's start, whichever of the two is asked first.
        private static bool aimedBefore, aimedNow, ownsA, ownsTriggers;
        public static bool TakesA => ownsA || (updatedFrame == Time.frameCount ? aimedBefore : aimedNow);
        public static bool TakesTriggers => Active || ownsTriggers;

        // The row a pointer or a chapter selected last: the list must not scroll to it (see ScrollToSelectedPatch).
        private static OptionEntry selectedRow;
        private static float selectedAt = -10f;
        internal static bool JustSelected(Component row) =>
            selectedRow != null && row != null && row.gameObject == selectedRow.gameObject && Time.unscaledTime - selectedAt < 0.5f;

        // From VrFrame, once a frame.
        public static void Update()
        {
            updatedFrame = Time.frameCount;
            aimedBefore = aimedNow;
            aimedNow = false;
            if (!VrInput.Right.Primary.Down) ownsA = false;
            if (!VrInput.Left.Trigger.Down && !VrInput.Right.Trigger.Down) ownsTriggers = false;

            var screen = VrOptionsTab.Open;
            var menu = Matrix4x4.identity;
            var vr = VrCamera.Instance;
            var rig = vr != null ? vr.transform.parent : null;
            var on = screen != null && screen.isActiveAndEnabled && rig != null && VrXr.IsRunning && VrUi.Instance != null && VrUi.Instance.Menu(out menu);
            if (on != Active)
            {
                Active = on;
                foreach (var pointer in Both)
                {
                    Drop(pointer);
                    pointer.Placed = false;
                    pointer.Target = null;
                    pointer.Does = Kind.None;
                    pointer.OnMenu = false;
                    pointer.Rests = false;
                }
                if (logs++ < 20) Plugin.Log.LogInfo($"Menu pointers: {(on ? "on" : "off")}");
            }
            if (!on) return;

            var locked = Locked(screen);
            var area = VrOptionsLayout.Area(screen);
            foreach (var pointer in Both)
            {
                Place(pointer);
                var was = pointer.Target;
                pointer.Target = null;
                pointer.Does = Kind.None;
                pointer.OnMenu = false;
                if (pointer.Tracked)
                {
                    var world = menu.inverse;
                    pointer.OnMenu = OptionsMath.OnMenu(world.MultiplyPoint3x4(rig.TransformPoint(pointer.At)),
                        world.MultiplyVector(rig.TransformVector(pointer.Turn * Vector3.forward)), Beyond, out pointer.Spot, out _);
                }
                if (pointer.Holds != Kind.None)
                {
                    Follow(pointer);
                    continue;
                }
                if (pointer.OnMenu) pointer.Target = Under(pointer.Spot, area, locked, out pointer.Does);
                if (pointer.Target != was && pointer.Target != null && !pointer.Rests) pointer.Hand.Buzz(0.1f, 0.01f);
            }
            aimedNow = Right.Target != null || Right.Holds != Kind.None;

            // The stick moved the selection: pointers at rest leave it there.
            var stick = Mathf.Abs(VrInput.Left.Stick.y) > StickMoves;
            foreach (var pointer in Both)
            {
                if (stick)
                {
                    pointer.Rests = true;
                    pointer.RestsAt = pointer.Turn;
                }
                else if (pointer.Rests && VrToolSteady.Angle(pointer.RestsAt, pointer.Turn) > Wakes) pointer.Rests = false;
            }

            if (active.Target == null && active.Holds == Kind.None)
            {
                var other = active == Right ? Left : Right;
                if (other.Target != null && !other.Rests) active = other;
            }
            foreach (var pointer in Both)
            {
                var byTrigger = pointer.Hand.Trigger.Pressed;
                var byA = pointer == Right && pointer.Hand.Primary.Pressed && aimedBefore;
                if (byTrigger) ownsTriggers = true;
                if (byA) ownsA = true;
                if ((!byTrigger && !byA) || pointer.Target == null || pointer.Holds != Kind.None) continue;
                active = pointer;
                pointer.Rests = false;
                Press(pointer, !byTrigger);
                // It may have closed the options or shown another tab.
                if (screen == null || !screen.isActiveAndEnabled) return;
            }
            if (active.Target != null && !active.Rests && !Dragging)
            {
                var row = active.Target.GetComponentInParent<OptionEntry>();
                if (row != null) Select(row);
            }
        }

        // The controller's aim, steadied.
        private static void Place(Pointer pointer)
        {
            pointer.Tracked = pointer.Hand.TryGetPointerPose(out var at, out var turn, out var aimed);
            if (!pointer.Tracked)
            {
                pointer.Placed = false;
                return;
            }
            if (!pointer.Placed)
            {
                pointer.Placed = true;
                if (logs++ < 20 && pointer.Hand.TryGetGripPose(out _, out var held))
                    Plugin.Log.LogInfo($"Menu pointers: the {pointer.Hand.Name} beam by the {(aimed ? "aim" : "grip")} pose, {Quaternion.Angle(held, turn):0}° off the grip's; the hands' tilt of {VrSettings.HandTilt.Value:0}° left out");
                pointer.At = at;
                pointer.Turn = turn;
                return;
            }
            VrToolSteady.HandSmoothing(pointer.Holds != Kind.None ? SmoothHeld : Smooth, out var within, out var angle, out var lag);
            var dt = Time.unscaledDeltaTime;
            pointer.At = Vector3.Lerp(pointer.At, at, VrToolSteady.Follow((at - pointer.At).magnitude, within, lag, dt));
            pointer.Turn = Quaternion.Slerp(pointer.Turn, turn, VrToolSteady.Follow(VrToolSteady.Angle(pointer.Turn, turn), angle, lag, dt));
        }

        // Where a spot of the menu (0 to 1) lies in a part's own frame; the parts' canvas fills the menu.
        private static Vector2 In(RectTransform part, RectTransform canvas, Vector2 spot)
        {
            var all = canvas.rect;
            return part.InverseTransformPoint(canvas.TransformPoint(new Vector3(all.xMin + spot.x * all.width, all.yMin + spot.y * all.height, 0f)));
        }

        private static RectTransform CanvasOf(Component part)
        {
            var canvas = part.GetComponentInParent<Canvas>();
            return canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
        }

        // The control under a spot: in the options, or in the question the game asks over them (unsaved changes, back to
        // the defaults). The bar first, then the smallest.
        private static Selectable Under(Vector2 spot, Transform area, bool locked, out Kind does)
        {
            does = Kind.None;
            var count = Selectable.allSelectableCount;
            if (found.Length < count) found = new Selectable[count * 2];
            count = Selectable.AllSelectablesNoAlloc(found);
            Selectable best = null;
            var least = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                var one = found[i];
                if (one == null || !one.isActiveAndEnabled || !one.IsInteractable()) continue;
                if (locked ? one.GetComponentInParent<LynxPopup>() == null : !one.transform.IsChildOf(area)) continue;
                var rect = one.transform as RectTransform;
                var canvas = rect != null ? CanvasOf(one) : null;
                if (canvas == null) continue;
                var at = In(rect, canvas, spot);
                var size = rect.rect;
                var bar = one is Scrollbar;
                if (bar) size.xMin -= BarReach;
                if (!size.Contains(at)) continue;
                // A row scrolled out of its list is not there.
                var scroll = one.GetComponentInParent<ScrollRect>();
                if (scroll != null && scroll.viewport != null && one.transform.IsChildOf(scroll.viewport) && !scroll.viewport.rect.Contains(In(scroll.viewport, canvas, spot))) continue;
                if (VrUtil.GroupAlpha(one.transform) < 0.1f) continue;
                var large = bar ? 0f : size.width * size.height;
                if (large >= least) continue;
                least = large;
                best = one;
            }
            for (var i = 0; i < count; i++) found[i] = null;
            if (best != null) does = best is Scrollbar ? Kind.Scroll : best is Slider ? Kind.Slide : Kind.Press;
            return best;
        }

        // A row becomes the selected one, without the list scrolling to it.
        internal static void Select(OptionEntry row)
        {
            var button = row != null ? RowButton(row) : null;
            var system = EventSystem.current;
            if (button == null || system == null || !row.isActiveAndEnabled || system.currentSelectedGameObject == button.gameObject) return;
            selectedRow = row;
            selectedAt = Time.unscaledTime;
            system.SetSelectedGameObject(button.gameObject);
        }

        private static void Press(Pointer pointer, bool byA)
        {
            var target = pointer.Target;
            pointer.Hand.Buzz(0.35f, 0.03f);
            if (logs++ < 60) Plugin.Log.LogInfo($"Menu pointers: the {pointer.Hand.Name} hand {(byA ? "(A) " : "")}{(pointer.Does == Kind.Press ? "presses" : "takes")} '{VrUtil.Chain(target.transform, 3)}'");
            if (pointer.Does != Kind.Press)
            {
                pointer.Holds = pointer.Does;
                pointer.Held = target;
                pointer.HeldByA = byA;
                pointer.GrabOff = 0f;
                if (target is Scrollbar bar && bar.handleRect != null)
                {
                    // Taken by its handle it stays under the beam as it was taken; beside it, it comes to the beam.
                    var canvas = CanvasOf(bar);
                    var y = canvas != null ? In(bar.handleRect, canvas, pointer.Spot).y - bar.handleRect.rect.center.y : 0f;
                    if (Mathf.Abs(y) <= bar.handleRect.rect.height * 0.5f) pointer.GrabOff = y;
                }
                Follow(pointer);
                return;
            }
            var row = target.GetComponentInParent<OptionEntry>();
            if (row != null && RowButton(row) != null && RowButton(row).gameObject == target.gameObject && VrOptions.NextChoice(row)) return;
            var system = EventSystem.current;
            if (system == null) return;
            // The click alone: button down would make what is pressed the selected thing, and its row would lose its hint.
            var click = new PointerEventData(system) { button = PointerEventData.InputButton.Left, clickCount = 1 };
            ExecuteEvents.Execute(target.gameObject, click, ExecuteEvents.pointerClickHandler);
        }

        // What a pointer holds follows its beam until the button is let go.
        private static void Follow(Pointer pointer)
        {
            var held = pointer.HeldByA ? pointer.Hand.Primary.Down : pointer.Hand.Trigger.Down;
            if (!held || pointer.Held == null || !pointer.Held.isActiveAndEnabled || !pointer.Tracked)
            {
                Drop(pointer);
                return;
            }
            // Beside the menu it follows still, up and down or across, until the beam points away from it.
            if (pointer.Spot == Vector2.zero && !pointer.OnMenu) return;
            var canvas = CanvasOf(pointer.Held);
            if (canvas == null) return;
            if (pointer.Held is Slider slider)
            {
                var way = slider.handleRect != null ? slider.handleRect.parent as RectTransform : slider.transform as RectTransform;
                if (way == null || way.rect.width < 1f) return;
                var before = slider.value;
                slider.normalizedValue = Mathf.Clamp01(Mathf.InverseLerp(way.rect.xMin, way.rect.xMax, In(way, canvas, pointer.Spot).x));
                if (slider.wholeNumbers && !Mathf.Approximately(before, slider.value)) pointer.Hand.Buzz(0.12f, 0.01f);
            }
            else if (pointer.Held is Scrollbar bar && bar.handleRect != null)
            {
                var way = bar.handleRect.parent as RectTransform;
                if (way == null) return;
                var value = OptionsMath.BarValue(In(way, canvas, pointer.Spot).y - pointer.GrabOff, way.rect.yMin, way.rect.height, bar.handleRect.rect.height);
                bar.value = bar.direction == Scrollbar.Direction.TopToBottom ? 1f - value : value;
            }
        }

        private static void Drop(Pointer pointer)
        {
            var held = pointer.Held;
            var slid = pointer.Holds == Kind.Slide;
            pointer.Holds = Kind.None;
            pointer.Held = null;
            if (!slid) return;
            if (held == null) return;
            VrOptions.SlideDone(held.GetComponentInParent<OptionEntry>());
            if (held is LynxSlider slider) slider.OnEndDrag(null);
        }

        // From VrUi, after the menu has been drawn: pens, beams and spots, for each eye.
        public static void Draw(CommandBuffer cmd, Matrix4x4 menu)
        {
            if (!Active || VrCamera.Instance == null) return;
            if (material == null) material = VrUtil.OverlayMaterial();
            if (builtFrame != Time.frameCount)
            {
                builtFrame = Time.frameCount;
                foreach (var pointer in Both) Build(pointer, menu);
            }
            foreach (var pointer in Both)
                if (pointer.Tracked && pointer.Mesh != null) cmd.DrawMesh(pointer.Mesh, Matrix4x4.identity, material, 0, 0);
        }

        private static readonly List<Vector3> vertices = new List<Vector3>();
        private static readonly List<Color> colors = new List<Color>();
        private static readonly List<int> triangles = new List<int>();
        // Across the pen: how far from its middle and how bright, so the ribbon looks round.
        private static readonly float[] PenAcross = { -1f, -0.55f, 0f, 0.55f, 1f };
        private static readonly float[] PenShade = { 0.35f, 0.75f, 1.25f, 0.75f, 0.35f };
        private const int SpotSides = 24;

        private static void Build(Pointer pointer, Matrix4x4 menu)
        {
            var vr = VrCamera.Instance;
            var rig = vr.transform.parent;
            if (!pointer.Tracked || rig == null) return;
            var scale = VrCamera.WorldScale;
            var at = rig.TransformPoint(pointer.At);
            var way = (rig.rotation * (pointer.Turn * Vector3.forward)).normalized;
            var head = vr.transform.position;
            vertices.Clear();
            colors.Clear();
            triangles.Clear();

            // Where the beam ends: on the menu, else in the open.
            var world = menu.inverse;
            var tip = at + way * (PenAhead * scale);
            var meets = OptionsMath.OnMenu(world.MultiplyPoint3x4(tip), world.MultiplyVector(way), Beyond, out _, out var along);
            var end = tip + way * (meets ? along : BeamFree * scale);
            var side = Side(tip, way, head);
            var half = BeamWidth * 0.5f * scale;
            var clear = new Color(BeamColor.r, BeamColor.g, BeamColor.b, 0f);
            var far = meets ? BeamColor : clear;
            Strip(new[] { tip, end }, new[] { half, half }, side, new[] { -1f, 0f, 1f }, new[] { clear, BeamColor, clear, clear, far, clear });

            if (meets)
            {
                var color = pointer.Target != null || pointer.Holds != Kind.None ? SpotOn : SpotColor;
                var right = ((Vector3)menu.GetColumn(0)).normalized;
                var up = ((Vector3)menu.GetColumn(1)).normalized;
                var radius = SpotRadius * scale * (pointer.Holds != Kind.None ? 0.75f : 1f);
                var middle = vertices.Count;
                vertices.Add(end);
                colors.Add(color);
                for (var i = 0; i <= SpotSides; i++)
                {
                    var angle = 2f * Mathf.PI * i / SpotSides;
                    var out_ = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                    vertices.Add(end + out_ * (radius * 0.75f));
                    colors.Add(color);
                    vertices.Add(end + out_ * radius);
                    colors.Add(new Color(color.r, color.g, color.b, 0f));
                    if (i == 0) continue;
                    var b = middle + 1 + i * 2;
                    triangles.Add(middle); triangles.Add(b - 2); triangles.Add(b);
                    triangles.Add(b - 2); triangles.Add(b - 1); triangles.Add(b);
                    triangles.Add(b - 1); triangles.Add(b + 1); triangles.Add(b);
                }
            }

            // The pen over its beam.
            var shades = new Color[PenAcross.Length * 4];
            for (var i = 0; i < shades.Length; i++)
            {
                var shade = PenShade[i % PenAcross.Length];
                shades[i] = new Color(Mathf.Min(PenColor.r * shade, 1f), Mathf.Min(PenColor.g * shade, 1f), Mathf.Min(PenColor.b * shade, 1f), 1f);
            }
            Strip(new[] { at - way * (PenBack * scale), at - way * ((PenBack - 0.003f) * scale), at + way * ((PenAhead - PenTip) * scale), tip },
                new[] { PenRadius * 0.7f * scale, PenRadius * scale, PenRadius * scale, PenRadius * 0.15f * scale }, Side(at, way, head), PenAcross, shades);

            if (pointer.Mesh == null)
            {
                pointer.Mesh = new Mesh { name = $"ShipbreakerVR menu pointer {pointer.Hand.Name}", hideFlags = HideFlags.HideAndDontSave };
                pointer.Mesh.MarkDynamic();
            }
            pointer.Mesh.Clear();
            pointer.Mesh.SetVertices(vertices);
            pointer.Mesh.SetColors(colors);
            pointer.Mesh.SetTriangles(triangles, 0, false);
        }

        // Across a ribbon along `way` that shows its face to the head.
        private static Vector3 Side(Vector3 at, Vector3 way, Vector3 head)
        {
            var side = Vector3.Cross(way, head - at);
            return side.sqrMagnitude > 1e-8f ? side.normalized : Vector3.Cross(way, Vector3.up).normalized;
        }

        // A ribbon through points, so wide to either side at each, its columns `across` (-1 to 1) in those colors.
        private static void Strip(Vector3[] points, float[] half, Vector3 side, float[] across, Color[] shades)
        {
            var first = vertices.Count;
            var columns = across.Length;
            for (var p = 0; p < points.Length; p++)
                for (var c = 0; c < columns; c++)
                {
                    vertices.Add(points[p] + side * (half[p] * across[c]));
                    colors.Add(shades[p * columns + c]);
                }
            for (var p = 0; p + 1 < points.Length; p++)
                for (var c = 0; c + 1 < columns; c++)
                {
                    var a = first + p * columns + c;
                    triangles.Add(a); triangles.Add(a + 1); triangles.Add(a + columns);
                    triangles.Add(a + 1); triangles.Add(a + columns + 1); triangles.Add(a + columns);
                }
        }

        private static void Release()
        {
            Active = false;
            foreach (var pointer in Both)
            {
                pointer.Holds = Kind.None;
                pointer.Held = pointer.Target = null;
                if (pointer.Mesh != null) Object.Destroy(pointer.Mesh);
                pointer.Mesh = null;
            }
            if (material != null) Object.Destroy(material);
            material = null;
            selectedRow = null;
        }
    }

    // A selected row comes to the list's top or bottom edge if it is not wholly in view, and the first one takes the list
    // to its top: right for keys, but under a beam the list would slip away from what is pointed at.
    [HarmonyPatch(typeof(ScrollController), nameof(ScrollController.ScrollToItemTopAnchored))]
    internal static class ScrollToSelectedPatch
    {
        private static bool Prefix(ScrollController __instance, RectTransform selectedItem)
        {
            if (!VrMenuPointer.JustSelected(selectedItem)) return true;
            __instance.UpdateSelectedItemData(selectedItem);
            return false;
        }
    }
}
