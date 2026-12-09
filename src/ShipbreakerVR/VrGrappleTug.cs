using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipbreakerVR
{
    // Loosening by pulling (Raik, 2026-12-09, release 0.35.0, experimental): taking hold of a part fixed to the ship
    // with the grapple does not yet loosen it; the hand has to pull the grapple back a few centimeters, along where it
    // pointed when it took hold, and keep the pull up. The game loosens a grappled part through its rope
    // (LaserRope.ApplyPositionForce: each physics step the rope's spring force goes into the part's joint,
    // BreakableJointComponent.ApplyForce with ForceAppliedBy.Grapple, the joint giving way once its stress reaches its
    // TotalDurability). With this on, that force is replaced while the player's rope gives it: nothing below From of
    // the pull, then from slow to full at Full, at full the whole durability in FullSeconds (or the game's own force,
    // when that is more, as when reeling in under a pull). The grapple and its beam still move and bend as the game
    // has them, and reeling in without a pull draws the player towards the part, the joint holding.
    // The pull: the hand's grip position in tracking space, against the furthest forward it was along that direction
    // since it took hold (so a hand that first gives a little and then pulls counts from there). Tracking space, so
    // being drawn along by the rope does not count as a pull.
    // So the part does not fly off once it comes loose with the rope stretched: for Calm seconds after, the rope's
    // force on it is cut down (from CalmForce back to all of it) and its speed against the player held to at most
    // CalmSpeed.
    // The hand hums with the pull (VrToolHaptics), as with a heavy part pulled off the aim's middle.
    internal static class VrGrappleTug
    {
        public const float From = 0.02f;
        public const float Full = 0.12f;
        public const float FullSeconds = 2.5f;
        public const float Calm = 0.75f;
        public const float CalmForce = 0.1f;
        public const float CalmSpeed = 1.5f;

        private static readonly AccessTools.FieldRef<LaserRope, bool> IsPlayer = AccessTools.FieldRefAccess<LaserRope, bool>("mIsPlayer");
        private static readonly AccessTools.FieldRef<GrapplingHook, Rigidbody> PlayerBody = AccessTools.FieldRefAccess<GrapplingHook, Rigidbody>("m_PlayerRigidbody");

        public static bool On => VrXr.IsRunning && VrSettings.GrappleTug.Value;

        // While the player's rope puts its force into a joint.
        internal static bool inRope;
        // The pull now, 0 to 1 (Gate of the hand's pull), and while a part is held whether it is fixed by a joint.
        public static float Pull { get; private set; }
        public static bool Holding { get; private set; }

        private static BreakableJointComponent heldJoint;
        private static VrHand hand;
        private static Vector3 forward;
        private static float furthest;
        private static StructurePart calmed;
        private static Rigidbody fixedTo;
        private static float calmUntil = -1f;
        private static float pulledFrom = -1f;
        private static int logs;

        // How much of the loosening a pull of so many meters gives.
        internal static float Gate(float pull) => Mathf.Clamp01(Mathf.InverseLerp(From, Full, pull));

        // The pull along forward: how far the hand is behind the furthest forward it was.
        internal static float Along(Vector3 position, Vector3 forward, ref float furthest)
        {
            var at = Vector3.Dot(position, forward);
            if (at > furthest) furthest = at;
            return furthest - at;
        }

        // How much of the rope's force reaches a part come loose, so long after: CalmForce at once, all of it at Calm.
        internal static float CalmShare(float since) => since >= Calm ? 1f : Mathf.Lerp(CalmForce, 1f, Mathf.Clamp01(since / Calm));

        // Each frame, from VrToolHaptics: the hand holding the grapple and its pull.
        public static void Update()
        {
            var hook = GameRefs.Grapple;
            var joint = On && hook != null && !VrTetherMode.On && hook.GrappledRigidbody != null ? hook.GrappledBreakableJoint : null;
            if (joint != null && joint.IsBroken) joint = null;
            var holder = joint != null ? VrToolHaptics.Holding(EquipmentController.Equipment.GrappleHook) : null;
            if (joint == null || holder == null || !holder.Input.TryGetAimPose(out var position, out var rotation, out _))
            {
                if (Holding && heldJoint != null && logs++ < 30)
                    Plugin.Log.LogInfo($"Grapple tug: let go, {(heldJoint != null && !heldJoint.IsBroken ? $"{heldJoint.GetJointDurability * 100f:0} % of the joint left" : "the joint gave way")}");
                Holding = false;
                heldJoint = null;
                Pull = 0f;
                pulledFrom = -1f;
                return;
            }
            if (joint != heldJoint || holder != hand)
            {
                heldJoint = joint;
                hand = holder;
                forward = rotation * Vector3.forward;
                furthest = Vector3.Dot(position, forward);
                pulledFrom = -1f;
                if (logs++ < 30) Plugin.Log.LogInfo($"Grapple tug: holding '{joint.name}' with the {holder.Name} hand, {joint.GetJointDurability * 100f:0} % of the joint left; it loosens only under a pull");
            }
            Holding = true;
            Pull = Gate(Along(position, forward, ref furthest));
            if (Pull > 0f && pulledFrom < 0f) pulledFrom = Time.time;
        }

        // From BreakableJointComponent.ApplyForce, while the player's rope gives its force: what reaches the joint.
        internal static bool Loosen(BreakableJointComponent joint, ref float force)
        {
            if (Pull <= 0f) return false;
            var asset = joint.BreakableJointAsset;
            var total = asset != null && asset.Data != null ? asset.Data.TotalDurability : 1000f;
            force = Pull * Mathf.Max(force, total * Time.fixedDeltaTime / FullSeconds);
            return true;
        }

        // After ApplyForce: the joint gave way under the rope.
        internal static void GaveWay(BreakableJointComponent joint)
        {
            // The game parts it from the ship a step later (through its entities): the body that then carries the
            // part is held, never the one it was fixed to.
            calmed = joint.StructurePart;
            fixedTo = calmed != null ? calmed.GetComponentInParent<Rigidbody>() : null;
            calmUntil = Time.time + Calm;
            if (logs++ < 30) Plugin.Log.LogInfo($"Grapple tug: '{joint.name}' came loose {(pulledFrom >= 0f ? $"{Time.time - pulledFrom:0.0} s after the pull began" : "")}; held calm for {Calm} s");
        }

        // From LaserRope.ApplyPositionForce of the player's rope: the force on a part just come loose cut down.
        internal static void CalmForceOn(ref Vector3 force)
        {
            if (calmed == null || Time.time >= calmUntil) return;
            force *= CalmShare(Calm - (calmUntil - Time.time));
        }

        // After it: the part's speed against the player held.
        internal static void CalmSpeedOf()
        {
            if (calmed == null) return;
            if (Time.time >= calmUntil)
            {
                calmed = null;
                return;
            }
            var body = calmed.GetComponentInParent<Rigidbody>();
            if (body == null || body == fixedTo || body.isKinematic) return;
            var hook = GameRefs.Grapple;
            var player = hook != null ? PlayerBody(hook) : null;
            var against = player != null ? player.velocity : Vector3.zero;
            var relative = body.velocity - against;
            var most = CalmSpeed * VrCamera.WorldScale;
            if (relative.sqrMagnitude > most * most) body.velocity = against + relative.normalized * most;
        }

        internal static bool PlayersRope(LaserRope rope) => rope != null && IsPlayer(rope);

        public static void Release()
        {
            heldJoint = null;
            hand = null;
            calmed = null;
            fixedTo = null;
            Holding = false;
            Pull = 0f;
            inRope = false;
        }
    }

    [HarmonyPatch(typeof(LaserRope), "ApplyPositionForce")]
    internal static class GrappleTugRopePatch
    {
        private static void Prefix(LaserRope __instance, ref Vector3 force, out bool __state)
        {
            __state = VrGrappleTug.On && VrGrappleTug.PlayersRope(__instance);
            if (!__state) return;
            VrGrappleTug.inRope = true;
            VrGrappleTug.CalmForceOn(ref force);
        }

        private static void Postfix(bool __state)
        {
            if (!__state) return;
            VrGrappleTug.inRope = false;
            VrGrappleTug.CalmSpeedOf();
        }
    }

    [HarmonyPatch(typeof(BreakableJointComponent), nameof(BreakableJointComponent.ApplyForce))]
    internal static class GrappleTugJointPatch
    {
        private static bool Prefix(BreakableJointComponent __instance, ref float forceMagnitude, BreakableJointComponent.ForceAppliedBy forceSource, out bool __state)
        {
            __state = false;
            if (!VrGrappleTug.inRope || forceSource != BreakableJointComponent.ForceAppliedBy.Grapple || __instance.IsBroken) return true;
            var hook = GameRefs.Grapple;
            if (hook == null || hook.GrappledBreakableJoint != __instance) return true;
            if (!VrGrappleTug.Loosen(__instance, ref forceMagnitude)) return false;
            __state = true;
            return true;
        }

        private static void Postfix(BreakableJointComponent __instance, bool __state)
        {
            if (__state && __instance.IsBroken) VrGrappleTug.GaveWay(__instance);
        }
    }
}
