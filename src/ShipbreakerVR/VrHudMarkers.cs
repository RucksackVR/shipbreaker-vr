using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ShipbreakerVR
{
    // The game's markers on the HUD, projected onto the visor (Gameplay > Experimental > HUD markers, on by default;
    // Raik, 2026-12-09, release 0.35.0): HUDMarker (HUDMarkerCanvasController): where a part in the hand belongs
    // (furnace, processor, barge; spawned by HUDIndicatorController), the reactor going critical (ReactorUIController),
    // the scanner's markers and the objectives' markers, with the distance in meters and an arrow at the edge when the
    // target is off the screen.
    // The other kind, ObjectHealthMarker (BBI.Unity.Game.UI.ObjectHealthUIController: a line with the icon, warning
    // sign and health pips over a part the game shows information on), is not made in VR (ObjectHealthMarkerPatch):
    // Raik, after seeing it on the visor: the information window in the middle already tells all of it. Its projection
    // onto the visor is kept on the branch archiv/objekt-marker-visier.
    // HUDMarker sets its RectTransform's position to LynxCameraController.MainCamera.WorldToScreenPoint, which is a canvas
    // point only on an overlay canvas; on the HUD canvas the mod attached to the UI camera they landed far off it (as
    // the call prompt at the Hab's terminal did, see UITrackTransformPatch). And the flat camera's view is not the
    // visor's. So a transpiler gives these methods a view of the visor instead: the main camera's transform is a
    // transform at the head facing as the visor does, WorldToScreenPoint the place where the line from the head to the
    // point crosses the visor, in the HUD texture's pixels, the screen's size that of the HUD texture, and the position
    // set is that pixel turned into the HUD canvas's plane. The game's own clamping to the screen's edges, its arrows,
    // its side flipping and its scaling by distance then work on the visor as they do on the flat screen.
    // The visor is the one drawn last frame (VrUi.Visor), so a marker trails a quick turn of the head by a frame.
    internal static class VrHudMarkers
    {
        static VrHudMarkers() => VrSession.OnUnload("HUD markers", Release);

        private static GameObject viewObject;
        private static int viewFrame = -1;
        private static bool viewOn;
        private static Matrix4x4 visor;
        private static Vector3 head;
        private static int width, height;
        private static int logs;

        private static bool Wanted => VrSettings.HudMarkers == null || VrSettings.HudMarkers.Value;

        // Whether this frame the markers see the visor; sets the view up once a frame.
        private static bool On()
        {
            if (viewFrame == Time.frameCount) return viewOn;
            viewFrame = Time.frameCount;
            viewOn = false;
            if (!VrXr.IsRunning || !Wanted) return false;
            var ui = VrUi.Instance;
            if (ui == null || !ui.Visor(out visor, out head) || !ui.TexturePixels(out width, out height)) return false;
            var forward = ((Vector3)visor.GetColumn(2)).normalized;
            var up = ((Vector3)visor.GetColumn(1)).normalized;
            if (forward.sqrMagnitude < 0.5f || up.sqrMagnitude < 0.5f) return false;
            if (viewObject == null)
            {
                viewObject = new GameObject("ShipbreakerVR HUD marker view") { hideFlags = HideFlags.HideAndDontSave };
                UnityEngine.Object.DontDestroyOnLoad(viewObject);
            }
            viewObject.transform.SetPositionAndRotation(head, Quaternion.LookRotation(forward, up));
            viewOn = true;
            return true;
        }

        // In place of LynxCameraController.MainCameraTransform.
        public static Transform ViewTransform(Transform game) => On() ? viewObject.transform : game;

        public static int ScreenWidth(int game) => On() ? width : game;

        public static int ScreenHeight(int game) => On() ? height : game;

        // In place of Camera.WorldToScreenPoint: the visor's pixel the point is seen at from the head, and its depth
        // along the visor's forward (below 0 behind the head, mirrored through the middle as a camera does).
        public static Vector3 ToScreen(Camera camera, Vector3 point)
        {
            if (!On()) return camera.WorldToScreenPoint(point);
            var place = OnVisor(visor, head, point, out var depth);
            return new Vector3((place.x + 0.5f) * width, (place.y + 0.5f) * height, depth);
        }

        // Where the line from the head to a point crosses the visor's plane, in the visor's coordinates (-0.5 to 0.5
        // across and up on the visor), and the point's depth along its forward.
        internal static Vector2 OnVisor(Matrix4x4 visor, Vector3 head, Vector3 point, out float depth)
        {
            Vector3 center = visor.GetColumn(3);
            var across = (Vector3)visor.GetColumn(0);
            var upward = (Vector3)visor.GetColumn(1);
            var forward = ((Vector3)visor.GetColumn(2)).normalized;
            var toPoint = point - head;
            depth = Vector3.Dot(toPoint, forward);
            var distance = toPoint.magnitude;
            if (distance < 1e-5f) return Vector2.zero;
            var facing = Vector3.Dot(toPoint / distance, forward);
            // Straight to the side the crossing is far out; kept finite, on its side.
            if (Mathf.Abs(facing) < 1e-3f) facing = facing < 0f ? -1e-3f : 1e-3f;
            var plane = Vector3.Dot(center - head, forward);
            var crossing = head + toPoint / distance * (plane / facing) - center;
            return new Vector2(Vector3.Dot(crossing, across) / across.sqrMagnitude, Vector3.Dot(crossing, upward) / upward.sqrMagnitude);
        }

        // In place of setting the marker's position to a screen point: on the HUD canvas, that pixel in its plane.
        public static void Place(Transform marker, Vector3 screen)
        {
            if (!On() || marker == null)
            {
                if (marker != null) marker.position = screen;
                return;
            }
            var canvas = marker.GetComponentInParent<Canvas>();
            if (canvas != null) canvas = canvas.rootCanvas;
            var ui = VrUi.Instance;
            if (canvas == null || ui == null || !ui.IsConverted(canvas) || canvas.worldCamera == null)
            {
                marker.position = screen;
                return;
            }
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)canvas.transform, screen, canvas.worldCamera, out var point))
                marker.position = point;
            if (logs++ < 4) Plugin.Log.LogInfo($"HUD markers: '{marker.name}' put on the visor at pixel ({screen.x:0}, {screen.y:0}) of {width}x{height}, {screen.z:0.0} m ahead");
        }

        private static void Release()
        {
            if (viewObject != null) UnityEngine.Object.Destroy(viewObject);
            viewObject = null;
            viewFrame = -1;
        }
    }

    // The calls in the markers' methods that place them on the flat screen, sent through VrHudMarkers.
    [HarmonyPatch]
    internal static class HudMarkerViewPatch
    {
        private static readonly string[] Targets =
        {
            "HUDMarker:Update", "HUDMarker:ClampScreenPosition",
        };

        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var target in Targets)
            {
                var parts = target.Split(':');
                var type = AccessTools.TypeByName(parts[0]);
                var method = type == null ? null : AccessTools.Method(type, parts[1]);
                if (method != null) yield return method;
                else Plugin.Log.LogWarning($"HUD markers: {target} not found");
            }
        }

        private static readonly Type Lynx = AccessTools.TypeByName("LynxCameraController");
        private static readonly MethodInfo MainTransform = AccessTools.PropertyGetter(Lynx, "MainCameraTransform");
        private static readonly MethodInfo Width = AccessTools.PropertyGetter(Lynx, "ScreenWidth");
        private static readonly MethodInfo Height = AccessTools.PropertyGetter(Lynx, "ScreenHeight");
        private static readonly MethodInfo ToScreen = AccessTools.Method(typeof(Camera), nameof(Camera.WorldToScreenPoint), new[] { typeof(Vector3) });
        private static readonly MethodInfo SetPosition = AccessTools.PropertySetter(typeof(Transform), nameof(Transform.position));

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var list = instructions.ToList();
            var replaced = 0;
            for (var i = 0; i < list.Count; i++)
            {
                var instruction = list[i];
                // The game's value stays on the stack and goes through the mod's, which keeps it without VR.
                if (instruction.Calls(MainTransform)) list.Insert(++i, Call(nameof(VrHudMarkers.ViewTransform)));
                else if (instruction.Calls(Width)) list.Insert(++i, Call(nameof(VrHudMarkers.ScreenWidth)));
                else if (instruction.Calls(Height)) list.Insert(++i, Call(nameof(VrHudMarkers.ScreenHeight)));
                else if (instruction.Calls(ToScreen)) Replace(instruction, nameof(VrHudMarkers.ToScreen));
                else if (instruction.Calls(SetPosition)) Replace(instruction, nameof(VrHudMarkers.Place));
                else continue;
                replaced++;
            }
            PatchReport.Count("HUD markers", original, replaced, "screen call(s)");
            return list;
        }

        private static CodeInstruction Call(string name) => new CodeInstruction(System.Reflection.Emit.OpCodes.Call, AccessTools.Method(typeof(VrHudMarkers), name));

        // Same stack (the object, then the argument), a static call instead; labels and blocks stay on the instruction.
        private static void Replace(CodeInstruction instruction, string name)
        {
            instruction.opcode = System.Reflection.Emit.OpCodes.Call;
            instruction.operand = AccessTools.Method(typeof(VrHudMarkers), name);
        }
    }

    // No object markers on the VR HUD (see VrHudMarkers): the game keeps a null in its list of them, which its own
    // removal passes over, so none is made until the part is shown again. Without VR, or with the HUD on the monitor,
    // as the game has it.
    [HarmonyPatch]
    internal static class ObjectHealthMarkerPatch
    {
        private static int logs;

        private static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("BBI.Unity.Game.UI.ObjectHealthUIController"), "CreateHealthMarker");

        private static bool Prefix(ref BBI.Unity.Game.ObjectHealthMarker __result)
        {
            var ui = VrUi.Instance;
            if (!VrXr.IsRunning || ui == null || !ui.Active) return true;
            __result = null;
            if (logs++ < 3) Plugin.Log.LogInfo("HUD markers: no object marker in VR, the information window tells it");
            return false;
        }
    }
}
