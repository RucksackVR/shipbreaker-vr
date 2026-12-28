using UnityEngine;

namespace ShipbreakerVR
{
    // Where the suit's hands sit against the controllers (Raik, 2026-12-28: "Handposition anpassen": built like the tools'
    // fitting; "hold the grip, then one sees the controller and how the hand in the game lies to it, can move the
    // controller without the hand moving, and so place the controller better for oneself").
    // On the fitting's platform (VrAdjust) a hand stays where it is in the room while its grip is held, a model of the
    // controller shows where the real one is, and letting go keeps how the two lie to each other.
    // Kept per hand as the hand's grip pose in the controller's own ("x y z / pitch yaw roll", VrToolFit.Hold). It is
    // applied where the controllers are read (VrInput.Hand): hand, tools, aim, climbing and everything else that asks for
    // the hand move with it as one piece, so a tool keeps its place in the hand. The laser pointers on menus and panels go
    // by the controller itself (TryGetPointerPose).
    internal static class VrHandFit
    {
        static VrHandFit() => VrSession.OnUnload("hand fit", Release);

        // No further from the controller than this, in meters and degrees.
        internal const float Furthest = 0.2f;
        internal const float MostTurned = 90f;

        private sealed class Side
        {
            public VrInput.Hand Hand;
            public readonly VrToolFit.Hold Hold = new VrToolFit.Hold();
            public bool Held;
            // The hand's grip pose while held still, in tracking space.
            public Vector3 At;
            public Quaternion Turn = Quaternion.identity;
            public GameObject Model;
        }

        private static Side left, right;
        private static Side Left => left ?? (left = new Side { Hand = VrInput.Left });
        private static Side Right => right ?? (right = new Side { Hand = VrInput.Right });
        private static Side Of(VrInput.Hand hand) => hand.IsLeft ? Left : Right;
        private static Material body, dark, bright;
        private static int logs;

        public static bool On => VrAdjust.Is(VrAdjust.Mode.HandPlace);

        internal static BepInEx.Configuration.ConfigEntry<string>[] Entries => new[] { Right.Hold.Entry, Left.Hold.Entry };

        public static void Bind()
        {
            const string hint = "Where the suit's hand sits against the {0} controller: from the controller's grip in centimeters, in the grip's own axes (z along the handle to the thumb's end), then its turn in degrees, as \"x y z / pitch yaw roll\". Stored by 'Adjust hand position' in the VR options; all 0 for the mod's own place.";
            Right.Hold.Entry = VrSettings.Bind("Justierung", "HandpositionRechts", "0 0 0 / 0 0 0", hint.Replace("{0}", "right"));
            Left.Hold.Entry = VrSettings.Bind("Justierung", "HandpositionLinks", "0 0 0 / 0 0 0", hint.Replace("{0}", "left"));
        }

        // From VrInput, with the controller's grip pose in tracking space: how the hand lies to it. False: just as it.
        public static bool Offset(VrInput.Hand hand, Vector3 controller, Quaternion controllerTurn, out Vector3 at, out Quaternion turn)
        {
            var side = Of(hand);
            if (side.Held)
            {
                Against(controller, controllerTurn, side.At, side.Turn, out at, out turn);
                return true;
            }
            return side.Hold.TryGet(out at, out turn) && (at != Vector3.zero || turn != Quaternion.identity);
        }

        // A turn undone, without the engine (tested).
        private static Quaternion Back(Quaternion turn) => new Quaternion(-turn.x, -turn.y, -turn.z, turn.w);

        // One pose as another one has it.
        internal static void Against(Vector3 from, Quaternion fromTurn, Vector3 pose, Quaternion poseTurn, out Vector3 at, out Quaternion turn)
        {
            var inverse = Back(fromTurn);
            at = inverse * (pose - from);
            turn = inverse * poseTurn;
        }

        // A pose of the controller's (its grip, its aim), moved with the hand's offset as one rigid piece.
        internal static void Carry(Vector3 grip, Quaternion gripTurn, Vector3 at, Quaternion turn, ref Vector3 position, ref Quaternion rotation)
        {
            var by = gripTurn * turn * Back(gripTurn);
            position = grip + gripTurn * at + by * (position - grip);
            rotation = by * rotation;
        }

        // What is stored, within reach.
        internal static void Within(ref Vector3 at, ref Quaternion turn)
        {
            var far = at.magnitude;
            if (far > Furthest) at *= Furthest / far;
            var angle = 2f * Mathf.Acos(Mathf.Min(1f, Mathf.Abs(turn.w))) * Mathf.Rad2Deg;
            if (angle <= MostTurned) return;
            // The same axis, turned less.
            var axis = new Vector3(turn.x, turn.y, turn.z);
            axis *= Mathf.Sign(turn.w) / Mathf.Max(axis.magnitude, 1e-6f);
            var half = MostTurned * Mathf.Deg2Rad * 0.5f;
            var s = Mathf.Sin(half);
            turn = new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(half));
        }

        // From VrAdjust, each frame on the platform, right after the controllers are read.
        public static void Update()
        {
            Update(Left);
            Update(Right);
        }

        private static void Update(Side side)
        {
            var hand = side.Hand;
            if (!side.Held)
            {
                if (!On || !hand.Grip.Pressed || !hand.TryGetGripPose(out var at, out var turn)) return;
                side.At = at;
                side.Turn = turn;
                side.Held = true;
                hand.Buzz(0.3f, 0.04f);
                if (logs++ < 30) Plugin.Log.LogInfo($"Hand fit: the {hand.Name} hand stays, its controller moves");
                return;
            }
            if (On && hand.Grip.Down) return;
            Keep(side);
        }

        // Let go: as the hand lies to the controller now it stays. Without a pose (tracking lost) all stays as it was.
        private static void Keep(Side side)
        {
            if (!side.Held) return;
            var known = side.Hand.TryGetControllerPose(out var controller, out var controllerTurn);
            side.Held = false;
            if (!known) return;
            Against(controller, controllerTurn, side.At, side.Turn, out var at, out var turn);
            Within(ref at, ref turn);
            side.Hold.Store(at, turn);
            side.Hand.Buzz(0.5f, 0.06f);
        }

        // From VrAdjust as the fitting ends, whichever way.
        public static void End()
        {
            Keep(Left);
            Keep(Right);
            Clear();
        }

        // From VrFrame, once the rig is placed: the controllers' models where the real ones are, while their grips are held.
        public static void Place()
        {
            if (!On && left?.Model == null && right?.Model == null) return;
            Place(Left);
            Place(Right);
        }

        private static void Place(Side side)
        {
            var rig = VrCamera.Instance != null ? VrCamera.Instance.transform.parent : null;
            var at = Vector3.zero;
            var turn = Quaternion.identity;
            var show = On && side.Held && rig != null && side.Hand.TryGetControllerPose(out at, out turn);
            if (show && side.Model == null) side.Model = Build(side.Hand, turn);
            if (side.Model == null) return;
            if (side.Model.activeSelf != show) side.Model.SetActive(show);
            if (!show) return;
            side.Model.transform.SetPositionAndRotation(rig.TransformPoint(at), rig.rotation * turn);
            side.Model.transform.localScale = Vector3.one * VrCamera.WorldScale;
        }

        // A plain controller out of simple shapes, the same for every make: the handle along the grip pose, the head with
        // stick and buttons along the way it points, as the menu's beams go. Sizes in meters, estimated from the Touch
        // controllers; the buttons where the button hints have them (VrButtonHints).
        private static GameObject Build(VrInput.Hand hand, Quaternion grip)
        {
            if (body == null)
            {
                body = VrAdjustMirror.Unlit(new Color(0.62f, 0.64f, 0.67f, 1f), null);
                dark = VrAdjustMirror.Unlit(new Color(0.16f, 0.17f, 0.19f, 1f), null);
                bright = VrAdjustMirror.Unlit(new Color(1f, 0.764f, 0f, 1f), null);
            }
            var root = new GameObject($"ShipbreakerVR Controller {hand.Name}");
            var aim = Quaternion.identity;
            if (hand.TryGetPointerPose(out _, out var pointing, out _)) aim = Quaternion.Inverse(grip) * pointing;
            var side = hand.IsLeft ? -1f : 1f;
            var upright = Quaternion.Euler(90f, 0f, 0f);
            Part(root, PrimitiveType.Capsule, body, new Vector3(0f, 0f, -0.012f), upright, new Vector3(0.03f, 0.056f, 0.034f));
            Part(root, PrimitiveType.Cylinder, body, aim * new Vector3(0f, 0.022f, 0.034f), aim, new Vector3(0.05f, 0.007f, 0.056f));
            Part(root, PrimitiveType.Cylinder, dark, aim * new Vector3(0f, 0.0295f, 0.034f), aim, new Vector3(0.044f, 0.0007f, 0.05f));
            Part(root, PrimitiveType.Cylinder, dark, aim * new Vector3(0.011f * side, 0.035f, 0.034f), aim, new Vector3(0.007f, 0.006f, 0.007f));
            Part(root, PrimitiveType.Cylinder, body, aim * new Vector3(0.011f * side, 0.042f, 0.034f), aim, new Vector3(0.015f, 0.0015f, 0.015f));
            Part(root, PrimitiveType.Cylinder, bright, aim * new Vector3(-0.010f * side, 0.031f, 0.028f), aim, new Vector3(0.009f, 0.0015f, 0.009f));
            Part(root, PrimitiveType.Cylinder, bright, aim * new Vector3(-0.004f * side, 0.031f, 0.043f), aim, new Vector3(0.009f, 0.0015f, 0.009f));
            // The trigger, under the head's front.
            Part(root, PrimitiveType.Cube, dark, aim * new Vector3(0f, 0.004f, 0.05f), aim * Quaternion.Euler(-20f, 0f, 0f), new Vector3(0.016f, 0.026f, 0.012f));
            return root;
        }

        private static void Part(GameObject root, PrimitiveType shape, Material material, Vector3 at, Quaternion turn, Vector3 size)
        {
            var part = GameObject.CreatePrimitive(shape);
            Object.Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(root.transform, false);
            part.transform.localPosition = at;
            part.transform.localRotation = turn;
            part.transform.localScale = size;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void Clear()
        {
            foreach (var side in new[] { left, right })
            {
                if (side == null) continue;
                if (side.Model != null) Object.Destroy(side.Model);
                side.Model = null;
            }
            foreach (var material in new[] { body, dark, bright })
                if (material != null) Object.Destroy(material);
            body = dark = bright = null;
        }

        private static void Release()
        {
            if (left != null) left.Held = false;
            if (right != null) right.Held = false;
            Clear();
        }
    }
}
