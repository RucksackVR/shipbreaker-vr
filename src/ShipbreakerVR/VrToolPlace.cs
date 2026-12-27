using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.XR;

namespace ShipbreakerVR
{
    // Raik (2026-11-26): where the grapple and the detonator hang on the body, and so where they are reached for, set in
    // the headset. With Justierung/WerkzeugPositionAnpassen on (in the VR options right under "Werkzeuggriff justieren"),
    // squeezing the grip at a hanging tool's place (the zone it is drawn from, VrToolBelt) takes hold of the tool
    // itself instead of drawing it: it moves and turns rigidly with the controller, and where the grip lets go it stays,
    // stored in the config (GreifhakenPlatz, ZuenderPlatz). Its zone goes with it: the grapple's ball around its grip,
    // the detonator's box by as much as the detonator moved. Switched off, the tools are drawn as before, from where they
    // were put. Kept as for right-handers (the body's x to the right); the left-handed get the mirror image, as all of
    // the belt (VrToolBelt.Sided). Empty entries: the mod's own places (VrBeltGrapple.BodyAt, DetonatorAt).
    // The charges' place behind the back since 2026-12-27 (Raik), a charge showing there now (VrBeltGrapple): stored in
    // SprengsatzPlatz, the space they are drawn from moves along. The cutter the same day (CutterPlatz): placed
    // near the shoulder its space there moves along, farther away it is drawn from a ball around its grip.
    // Nothing limits where a tool may hang; it is taken anywhere on its model, with either hand and with both (Hands).
    internal static class VrToolPlace
    {
        private static readonly VrToolFit.Hold GrappleHold = new VrToolFit.Hold();
        private static readonly VrToolFit.Hold DetonatorHold = new VrToolFit.Hold();
        private static readonly VrToolFit.Hold ChargeHold = new VrToolFit.Hold();
        private static readonly VrToolFit.Hold CutterHold = new VrToolFit.Hold();

        // Placing the tools on the body (VrAdjust, from the VR options).
        public static bool On => VrAdjust.Is(VrAdjust.Mode.ToolPlace);

        // For the tests: the stored places, so they can try the mod's own.
        internal static ConfigEntry<string>[] PlaceEntries => new[] { GrappleHold.Entry, DetonatorHold.Entry, ChargeHold.Entry, CutterHold.Entry };
        internal static ConfigEntry<string>[] Entries => PlaceEntries;

        public static void Bind()
        {
            // As Raik placed them in the headset, the standard since 2026-11-27 (before, empty: the mod's own places).
            GrappleHold.Entry = VrSettings.Bind("Justierung", "GreifhakenPlatz", "33.0 -72.2 -10.4 / 58.8 11.0 28.2",
                "Where the grapple hangs on the body: its body's middle in centimeters from the eye, in the axes the belt is measured in (x right, y up, z forward, as when looking down at the hip), then its turn against the body's heading in degrees (pitch, yaw, roll), as \"x y z / pitch yaw roll\". Stored while placing the tools; empty for the mod's place.");
            DetonatorHold.Entry = VrSettings.Bind("Justierung", "ZuenderPlatz", "-27.1 -76.1 3.4 / 44.2 41.4 17.5",
                "Where the charges' detonator hangs on the body: its middle in centimeters, in the axes its zone is measured in (x right, y up, z forward), then its turn against the body's heading in degrees (pitch, yaw, roll), as \"x y z / pitch yaw roll\". Stored while placing the tools; empty for the mod's place.");
            ChargeHold.Entry = VrSettings.Bind("Justierung", "SprengsatzPlatz", "",
                "Where the demo charges hang on the back: the charge's middle in centimeters, in the axes their space is measured in (from the eye with the head upright: x right, y up, z forward), then its turn against the body's heading in degrees (pitch, yaw, roll), as \"x y z / pitch yaw roll\". Stored while placing the tools; empty for the mod's place.");
            CutterHold.Entry = VrSettings.Bind("Justierung", "CutterPlatz", "",
                "Where the cutter hangs on the body: its mount in centimeters, in the axes the place over the shoulder is measured in (from the eye with the head upright: x right, y up, z forward), then its turn against the body's heading in degrees (pitch, yaw, roll), as \"x y z / pitch yaw roll\". Stored while placing the tools; empty for the mod's place over the shoulder.");
        }

        // The cutter's mount and turn on the body, in the axes of the places over the shoulder.
        public static void Cutter(out Vector3 at, out Quaternion turn)
        {
            if (CutterPlaced(out at, out turn)) return;
            at = VrBeltGrapple.CutterAt;
            turn = VrBeltGrapple.CutterTurn;
        }

        private static bool CutterPlaced(out Vector3 at, out Quaternion turn)
        {
            if (dragging != Tool.Cutter) return CutterHold.TryGet(out at, out turn);
            at = dragAt;
            turn = dragTurn;
            return true;
        }

        // Placed within this of the mod's place the cutter keeps its large space over the shoulder.
        private const float CutterNear = 0.25f;
        // Where a hand holds the cutter against its mount (the fits in the hands, VrToolFit): behind and a little above.
        private static readonly Vector3 CutterGrip = new Vector3(0f, 0.04f, -0.12f);

        // Whether the cutter hangs elsewhere than over the shoulder, and where its grip is then; else how far its space
        // over the shoulder is moved with it.
        public static bool CutterAway(out Vector3 grip, out Vector3 shift)
        {
            grip = shift = Vector3.zero;
            if (!CutterPlaced(out var at, out var turn)) return false;
            shift = at - VrBeltGrapple.CutterAt;
            if (shift.magnitude <= CutterNear) return false;
            grip = at + turn * CutterGrip;
            return true;
        }

        // The charge on the back, and how far the space the charges are drawn from is moved with it.
        public static void Charge(out Vector3 at, out Quaternion turn)
        {
            if (dragging == Tool.Charge)
            {
                at = dragAt;
                turn = dragTurn;
                return;
            }
            if (ChargeHold.TryGet(out at, out turn)) return;
            at = VrBeltGrapple.ChargeAt;
            turn = VrBeltGrapple.ChargeTurn;
        }

        public static Vector3 ChargeShift
        {
            get
            {
                Vector3 at;
                if (dragging == Tool.Charge) at = dragAt;
                else if (ChargeHold.Entry == null || !ChargeHold.TryGet(out at, out _)) return Vector3.zero;
                return at - VrBeltGrapple.ChargeAt;
            }
        }

        private static Quaternion GrappleDefaultTurn =>
            Quaternion.Euler(-VrBeltGrapple.MuzzleForward, 0f, 0f) * Quaternion.LookRotation(Vector3.down, Vector3.forward);

        // The grapple's body and turn against the heading, for right-handers (the caller sides them).
        public static void Grapple(out Vector3 at, out Quaternion turn)
        {
            if (dragging == Tool.Grapple)
            {
                at = dragAt;
                turn = dragTurn;
                return;
            }
            if (GrappleHold.TryGet(out at, out turn)) return;
            at = VrBeltGrapple.BodyAt;
            turn = GrappleDefaultTurn;
        }

        public static void Detonator(out Vector3 at, out Quaternion turn)
        {
            if (dragging == Tool.Detonator)
            {
                at = dragAt;
                turn = dragTurn;
                return;
            }
            if (DetonatorHold.TryGet(out at, out turn)) return;
            at = VrBeltGrapple.DetonatorAt;
            turn = Quaternion.identity;
        }

        // The grapple's grip zone's middle (VrToolBelt.GripAt), as it lies against the grapple's body.
        public static Vector3 GripAt(Vector3 defaultGrip)
        {
            // Not placed: the mod's grip, without an engine call (the tests run without the engine).
            Vector3 at;
            Quaternion turn;
            if (dragging == Tool.Grapple)
            {
                at = dragAt;
                turn = dragTurn;
            }
            else if (!GrappleHold.TryGet(out at, out turn)) return defaultGrip;
            var fromBody = Quaternion.Inverse(GrappleDefaultTurn) * (defaultGrip - VrBeltGrapple.BodyAt);
            return at + turn * fromBody;
        }

        // How far the detonator's box is moved with it.
        public static Vector3 DetonatorShift
        {
            get
            {
                Vector3 at;
                if (dragging == Tool.Detonator) at = dragAt;
                else if (!DetonatorHold.TryGet(out at, out _)) return Vector3.zero;
                return at - VrBeltGrapple.DetonatorAt;
            }
        }

        // A turn against the heading as the left-handed have it, or back.
        public static Quaternion Sided(Quaternion turn) =>
            VrToolBelt.LeftHanded ? new Quaternion(turn.x, -turn.y, -turn.z, turn.w) : turn;

        private enum Tool { None, Grapple, Detonator, Charge, Cutter }

        private static string NameOf(Tool tool) => tool == Tool.Grapple ? "grapple" : tool == Tool.Detonator ? "detonator" : tool == Tool.Cutter ? "cutter" : "demo charge";

        private static Vector3 RefOf(Tool tool) =>
            tool == Tool.Grapple ? VrToolBelt.HipRef : tool == Tool.Detonator ? VrToolBelt.ChargeRef : VrToolBelt.ShoulderRef;

        private static void PlaceOf(Tool tool, out Vector3 at, out Quaternion turn)
        {
            if (tool == Tool.Grapple) Grapple(out at, out turn);
            else if (tool == Tool.Detonator) Detonator(out at, out turn);
            else if (tool == Tool.Cutter) Cutter(out at, out turn);
            else Charge(out at, out turn);
        }

        private static Tool dragging;
        private static Vector3 dragAt;
        private static Quaternion dragTurn = Quaternion.identity;
        // The tool against the controller that leads, in tracking space.
        private static Vector3 grabAt;
        private static Quaternion grabTurn = Quaternion.identity;

        // The hands on the tool being placed (Raik, 2026-12-27: with both hands, and changing the grip): the one that took
        // hold last leads; when it lets go the other goes on from there, if it still holds. Only once both are open it stays.
        internal struct Hands
        {
            private bool left, right, leftLeads;

            public bool Any => left || right;
            public bool Has(bool isLeft) => isLeft ? left : right;
            public bool Leads(bool isLeft) => Has(isLeft) && (leftLeads == isLeft);

            public void Take(bool isLeft)
            {
                if (isLeft) left = true;
                else right = true;
                leftLeads = isLeft;
            }

            // True if the other hand leads from now on.
            public bool LetGo(bool isLeft)
            {
                var led = Leads(isLeft);
                if (isLeft) left = false;
                else right = false;
                if (!led || !Any) return false;
                leftLeads = !isLeft;
                return true;
            }
        }

        private static Hands hands;
        // The hand that leads now had no pose when it took over: it takes the tool as it lies once it has one again.
        private static bool regrab;

        // While a tool is dragged it lies on its place at once instead of gliding there (VrBeltGrapple.Settle).
        public static bool Dragging => dragging != Tool.None;

        // While that hand drags a tool: it draws nothing, holds nothing else and hands nothing over (VrToolFit.Blocks).
        public static bool Blocks(XRNode node) => dragging != Tool.None && hands.Has(node == XRNode.LeftHand);

        // A hand this near a tool's model takes hold of it, wherever on it, in meters at world scale 1.
        private const float TakeReach = 0.1f;

        // From VrToolBelt.Update with the zone the hand is in: true while this hand takes or drags a tool to place it,
        // and the zone then counts as none. While one is dragged the other hand draws nothing either. A hand whose
        // tracking is lost (behind the back) keeps the tool where it was last.
        public static bool Handle(VrInput.Hand hand, VrToolBelt.Zone zone)
        {
            if (dragging != Tool.None)
            {
                if (!On)
                {
                    Store();
                    return true;
                }
                if (hands.Has(hand.IsLeft))
                {
                    if (!hand.Grip.Down)
                    {
                        if (hands.LetGo(hand.IsLeft)) regrab = !Grab(hand.IsLeft ? VrInput.Right : VrInput.Left);
                        else if (!hands.Any) Store();
                    }
                    else if (hands.Leads(hand.IsLeft)) Move(hand);
                }
                else if (hand.Grip.Pressed && Distance(dragging, hand) <= TakeReach && Grab(hand))
                {
                    regrab = false;
                    hands.Take(hand.IsLeft);
                    hand.Buzz(0.4f, 0.05f);
                    Plugin.Log.LogInfo($"Tool place: {hand.Name} hand takes hold of the {NameOf(dragging)} too");
                }
                return true;
            }
            if (!On || !hand.Grip.Pressed) return false;
            // The tool whose model is nearest; with none in reach the one the zone is of.
            var tool = Tool.None;
            var nearest = TakeReach;
            foreach (var each in Tools)
            {
                var distance = Distance(each, hand);
                if (distance > nearest) continue;
                nearest = distance;
                tool = each;
            }
            if (tool == Tool.None)
                tool = zone == VrToolBelt.Zone.Grapple ? Tool.Grapple : zone == VrToolBelt.Zone.Detonator ? Tool.Detonator
                    : zone == VrToolBelt.Zone.DemoCharge ? Tool.Charge : zone == VrToolBelt.Zone.Cutter ? Tool.Cutter : Tool.None;
            if (tool == Tool.None || ModelOf(tool) == null) return false;
            PlaceOf(tool, out var at, out var turn);
            dragAt = at;
            dragTurn = turn;
            dragging = tool;
            if (!Grab(hand))
            {
                dragging = Tool.None;
                return false;
            }
            regrab = false;
            hands = default;
            hands.Take(hand.IsLeft);
            hand.Buzz(0.4f, 0.05f);
            Plugin.Log.LogInfo($"Tool place: {hand.Name} hand takes the {NameOf(tool)} to place it");
            return true;
        }

        private static readonly Tool[] Tools = { Tool.Grapple, Tool.Detonator, Tool.Charge, Tool.Cutter };
        private static readonly List<MeshFilter> Filters = new List<MeshFilter>();

        // The tool's model on the body; null while it does not hang there.
        private static Transform ModelOf(Tool tool) =>
            tool == Tool.Grapple ? VrBeltGrapple.GrappleOnBody : tool == Tool.Detonator ? VrBeltGrapple.DetonatorOnBody
            : tool == Tool.Charge ? VrBeltGrapple.ChargeOnBody : tool == Tool.Cutter ? VrBeltGrapple.CutterOnBody : null;

        // How far the hand is from the tool's parts (their boxes), in meters at world scale 1.
        private static float Distance(Tool tool, VrInput.Hand hand)
        {
            var model = ModelOf(tool);
            if (model == null || !hand.TryGetGripPose(out var at, out var turn) || !VrToolModels.TrackingToWorld(at, turn, out var world, out _))
                return float.MaxValue;
            var least = float.MaxValue;
            model.GetComponentsInChildren(false, Filters);
            foreach (var filter in Filters)
            {
                var shown = filter.GetComponent<MeshRenderer>();
                if (shown == null || !shown.enabled || filter.sharedMesh == null) continue;
                var part = filter.transform;
                var box = filter.sharedMesh.bounds;
                // Not the beams and effects on a tool.
                if (Vector3.Scale(box.size, part.lossyScale).magnitude > MostSize * VrCamera.WorldScale) continue;
                least = Mathf.Min(least, Vector3.Distance(world, part.TransformPoint(box.ClosestPoint(part.InverseTransformPoint(world)))));
            }
            Filters.Clear();
            return least == float.MaxValue ? least : least / VrCamera.WorldScale;
        }

        private const float MostSize = 1.2f;

        // The tool being placed, held by that hand from now on as it lies to it.
        private static bool Grab(VrInput.Hand hand)
        {
            if (!hand.TryGetGripPose(out var controller, out var controllerTurn) || !ToTracking(dragging, out var toolAt, out var toolTurn)) return false;
            grabAt = Quaternion.Inverse(controllerTurn) * (toolAt - controller);
            grabTurn = Quaternion.Inverse(controllerTurn) * toolTurn;
            return true;
        }

        // The tool's place and turn in tracking space, from the body's frame.
        private static bool ToTracking(Tool tool, out Vector3 at, out Quaternion turn)
        {
            at = Vector3.zero;
            turn = Quaternion.identity;
            if (!VrToolBelt.BodyFrame(out var neck, out var heading)) return false;
            PlaceOf(tool, out var local, out var localTurn);
            at = neck + heading * (VrToolBelt.Sided(local) - RefOf(tool));
            turn = heading * Sided(localTurn);
            return true;
        }

        private static void Move(VrInput.Hand hand)
        {
            if (regrab)
            {
                regrab = !Grab(hand);
                return;
            }
            if (!hand.TryGetGripPose(out var controller, out var controllerTurn) || !VrToolBelt.BodyFrame(out var neck, out var heading)) return;
            var at = controller + controllerTurn * grabAt;
            var turn = controllerTurn * grabTurn;
            dragAt = VrToolBelt.Sided(Quaternion.Inverse(heading) * (at - neck) + RefOf(dragging));
            dragTurn = Sided(Quaternion.Inverse(heading) * turn);
        }

        private static void Store()
        {
            var hold = dragging == Tool.Grapple ? GrappleHold : dragging == Tool.Detonator ? DetonatorHold : dragging == Tool.Cutter ? CutterHold : ChargeHold;
            var name = NameOf(dragging);
            dragging = Tool.None;
            hands = default;
            hold.Store(dragAt, dragTurn);
            Plugin.Log.LogInfo($"Tool place: the {name} stays at ({dragAt.x:0.00}, {dragAt.y:0.00}, {dragAt.z:0.00}) m, its zone with it");
        }
    }
}
