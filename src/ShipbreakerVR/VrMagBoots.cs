using UnityEngine;

namespace ShipbreakerVR
{
    // Magnetic boots, first step (Raik, 2026-12-09, release 0.35.0): X with a free left hand switches them on and off.
    // On, one still flies; once the soles come within Reach of a surface the feet point at, they hold to it: the body
    // turns upright to the surface and stands on straight legs, the head at standing height over it, moving with it.
    // Which surface: the way the feet point comes before how near it is (Raik: close by a wall but turned to the floor,
    // tipped 15 degrees forward, the boots go to the floor, even with the side of the boots against the wall). Rays
    // from the head in a cone around the body's down find surfaces; one counts only if it faces the body within
    // MostTilt, and of those within reach the best facing one wins. Only fixed things: no body, a kinematic one or one of
    // FixedMass at least.
    // Held: the body's speed is the surface's at the feet, and the head is drawn to its standing height. The surface
    // under the feet is looked for again each step; one turned within Follow of it is followed, the body turning over
    // smoothly (AlignTime). Walking (the left stick), edges, steps and the walking animation come later.
    // The legs: while the boots are on they stand straight below the hips (Stand), blended in and out over LegsTime; the
    // standing height is measured from the suit's own bones: eyes to soles.
    internal static class VrMagBoots
    {
        // Meters at world scale 1.
        private const float Reach = 0.2f;
        private const float LookFurther = 0.6f;
        private const float SoleBelowAnkle = 0.08f;
        // Degrees.
        public const float MostTilt = 50f;
        private const float Follow = 20f;
        private static readonly float[] Cone = { 0f, 20f, 40f };
        private const int Around = 8;
        // Seconds.
        private const float AlignTime = 0.35f;
        private const float HoldTime = 0.12f;
        private const float LegsTime = 0.3f;
        // m/s, kg.
        private const float MostPull = 3f;
        private const float FixedMass = 300f;

        public static bool On { get; private set; }
        public static bool Attached { get; private set; }

        private static Collider surface;
        private static Rigidbody surfaceBody;
        private static Vector3 surfaceNormal = Vector3.up;
        private static Vector3 surfacePoint;
        private static Vector3 headOffset;
        private static bool headKnown;
        private static float standHeight = 1.65f;
        private static bool heightMeasured;
        private static float legs;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private static int logs;

        private static Animator animator;
        private static readonly Transform[] Upper = new Transform[2];
        private static readonly Transform[] Lower = new Transform[2];
        private static readonly Transform[] Feet = new Transform[2];
        private static readonly Transform[] Toes = new Transform[2];

        // Whether a surface counts, by how it faces the body's up: within MostTilt.
        internal static bool Faces(Vector3 normal, Vector3 up) => Vector3.Angle(normal, up) <= MostTilt;

        // Of two surfaces, which the boots take: the better facing one, nearness only between alike ones.
        internal static float Score(Vector3 normal, Vector3 up, float soleDistance, float reach) =>
            Vector3.Dot(normal.normalized, up.normalized) - 0.05f * Mathf.Clamp01(Mathf.Max(soleDistance, 0f) / Mathf.Max(reach, 1e-4f));

        // From VrFrame, each frame: X switches; where the head sits on the body.
        public static void Update()
        {
            var player = VrToolCollide.Player();
            var cam = LynxCameraController.MainCameraTransform;
            if (player != null && cam != null)
            {
                headOffset = cam.position - player.position;
                headKnown = true;
            }
            if (!VrXr.IsRunning || !VrAim.Active || !VrSettings.MagBoots.Value)
            {
                if (On) Switch(false, "not in play");
                return;
            }
            if (VrInput.Left.Primary.Pressed && VrHand.Left.State == HandState.Empty && !VrClimb.TryGetHold(VrInput.Left, out _) && !VrHandDisplay.Open && !VrChargeDisarm.Ringing)
                Switch(!On, "X");
        }

        private static void Switch(bool on, string why)
        {
            On = on;
            if (!on) Detach("switched off");
            VrInput.Left.Buzz(on ? 0.35f : 0.2f, on ? 0.06f : 0.04f);
            if (logs++ < 60) Plugin.Log.LogInfo($"Magnetic boots: {(on ? "on" : "off")} ({why}), standing height {standHeight:0.00}{(heightMeasured ? "" : " (not yet measured)")}");
        }

        private static void Detach(string why)
        {
            if (!Attached) return;
            Attached = false;
            surface = null;
            surfaceBody = null;
            if (logs++ < 60) Plugin.Log.LogInfo($"Magnetic boots: let go ({why})");
        }

        // From VrFrame, each physics step.
        public static void FixedUpdate()
        {
            if (!On) return;
            var player = VrToolCollide.Player();
            var vr = VrCamera.Instance;
            if (player == null || vr == null || !headKnown) return;
            // Climbing holds the body itself.
            if (VrClimb.TryGetHold(VrInput.Left, out _) || VrClimb.TryGetHold(VrInput.Right, out _)) return;
            var scale = VrCamera.WorldScale;
            var up = vr.Playspace * Vector3.up;
            var head = player.position + headOffset;
            if (!Attached)
            {
                if (Seek(player, head, up, scale, out var hit, out var sole))
                {
                    Attached = true;
                    surface = hit.collider;
                    surfaceBody = hit.rigidbody;
                    surfaceNormal = hit.normal;
                    surfacePoint = hit.point;
                    VrInput.Left.Buzz(0.7f, 0.08f);
                    VrInput.Right.Buzz(0.7f, 0.08f);
                    if (logs++ < 60) Plugin.Log.LogInfo($"Magnetic boots: hold to '{hit.collider.name}' ({(hit.rigidbody != null ? $"{hit.rigidbody.mass:0} kg" : "fixed")}), soles {sole * 100f:0} cm off, surface {Vector3.Angle(hit.normal, up):0}° off the body's up");
                }
                return;
            }
            if (surface == null || !surface.enabled || !surface.gameObject.activeInHierarchy)
            {
                Detach("its surface is gone");
                return;
            }
            // The surface under the feet again; followed while it turns no more than Follow.
            if (Under(player, head, surfaceNormal, scale, out var under) && Vector3.Angle(under.normal, surfaceNormal) <= Follow)
            {
                surfaceNormal = under.normal;
                surfacePoint = under.point;
                if (under.collider != surface)
                {
                    surface = under.collider;
                    surfaceBody = under.rigidbody;
                }
            }
            var ground = surfaceBody != null ? surfaceBody.GetPointVelocity(surfacePoint) : Vector3.zero;
            var height = Vector3.Dot(head - surfacePoint, surfaceNormal);
            var pull = Mathf.Clamp((standHeight - height) / HoldTime, -MostPull * scale, MostPull * scale);
            player.velocity = ground + surfaceNormal * pull;
        }

        private static bool Seek(Rigidbody player, Vector3 head, Vector3 up, float scale, out RaycastHit best, out float bestSole)
        {
            best = default;
            bestSole = 0f;
            var found = false;
            var bestScore = float.MinValue;
            var down = -up;
            var side = Vector3.Cross(up, Mathf.Abs(Vector3.Dot(up, Vector3.forward)) < 0.9f ? Vector3.forward : Vector3.right).normalized;
            var sole = head + down * standHeight;
            var length = standHeight + LookFurther * scale;
            foreach (var tilt in Cone)
            {
                var count = tilt <= 0f ? 1 : Around;
                for (var i = 0; i < count; i++)
                {
                    var around = Quaternion.AngleAxis(360f * i / count, up) * side;
                    var dir = Quaternion.AngleAxis(tilt, around) * down;
                    if (!Nearest(player, head, dir, length / Mathf.Cos(tilt * Mathf.Deg2Rad), out var hit)) continue;
                    if (!Faces(hit.normal, up) || !Fixed(hit.rigidbody)) continue;
                    var distance = Vector3.Dot(sole - hit.point, hit.normal);
                    if (distance > Reach * scale || distance < -0.5f * standHeight) continue;
                    var score = Score(hit.normal, up, distance, Reach * scale);
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = hit;
                    bestSole = distance / scale;
                    found = true;
                }
            }
            return found;
        }

        private static bool Under(Rigidbody player, Vector3 head, Vector3 normal, float scale, out RaycastHit hit) =>
            Nearest(player, head, -normal, standHeight + LookFurther * scale, out hit) && Fixed(hit.rigidbody);

        private static bool Fixed(Rigidbody body) => body == null || body.isKinematic || body.mass >= FixedMass;

        // The nearest hit along a ray that is not the player, a loose tool or a trigger.
        private static bool Nearest(Rigidbody player, Vector3 from, Vector3 dir, float length, out RaycastHit nearest)
        {
            nearest = default;
            var count = Physics.RaycastNonAlloc(from, dir, Hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            var root = player.transform.root;
            for (var i = 0; i < count; i++)
            {
                var collider = Hits[i].collider;
                if (collider == null || collider.transform.root == root || VrLooseTools.Owns(collider)) continue;
                if (Hits[i].distance >= best) continue;
                best = Hits[i].distance;
                nearest = Hits[i];
            }
            return best < float.MaxValue;
        }

        // From VrBody: held to a surface, the body (the playspace) turns its up to the surface's, smoothly.
        public static Quaternion Align(Quaternion playspace, float dt)
        {
            if (!Attached) return playspace;
            var up = playspace * Vector3.up;
            var turn = Quaternion.FromToRotation(up, surfaceNormal);
            return Quaternion.Slerp(Quaternion.identity, turn, 1f - Mathf.Exp(-dt / AlignTime)) * playspace;
        }

        // From VrFrame, after the torso: straight legs while the boots are on, and the standing height from them.
        public static void LateUpdate()
        {
            legs = Mathf.MoveTowards(legs, On && VrXr.IsRunning ? 1f : 0f, Time.deltaTime / LegsTime);
            if (legs <= 0f || VrCamera.Instance == null || !Find()) return;
            var up = VrCamera.Instance.Playspace * Vector3.up;
            var cam = LynxCameraController.MainCameraTransform;
            var forward = cam != null ? Vector3.ProjectOnPlane(cam.forward, up) : Vector3.zero;
            if (forward.sqrMagnitude < 1e-4f && cam != null) forward = Vector3.ProjectOnPlane(-cam.up, up);
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.ProjectOnPlane(Vector3.forward, up).normalized;
            for (var i = 0; i < 2; i++) Stand(i, up, forward);
            if (legs >= 1f && cam != null && Feet[0] != null && Feet[1] != null)
            {
                var soles = (Feet[0].position + Feet[1].position) * 0.5f - up * SoleBelowAnkle;
                var measured = Vector3.Dot(cam.position - soles, up);
                if (measured > 0.8f && measured < 2.5f)
                {
                    if (!heightMeasured && logs++ < 60) Plugin.Log.LogInfo($"Magnetic boots: standing height measured from the suit, {measured:0.00} (eyes to soles)");
                    standHeight = measured;
                    heightMeasured = true;
                }
            }
        }

        // One leg straight below its hip, the foot flat with its toes ahead, by the legs' blend.
        private static void Stand(int i, Vector3 up, Vector3 forward)
        {
            var hip = Upper[i];
            var knee = Lower[i];
            var foot = Feet[i];
            if (hip == null || knee == null || foot == null) return;
            var down = -up;
            Point(hip, knee.position - hip.position, down);
            Point(knee, foot.position - knee.position, down);
            if (Toes[i] != null) Point(foot, Toes[i].position - foot.position, (forward * 0.94f - up * 0.34f).normalized);
        }

        private static void Point(Transform bone, Vector3 now, Vector3 wanted)
        {
            if (now.sqrMagnitude < 1e-8f) return;
            var turn = Quaternion.FromToRotation(now, wanted);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, legs) * bone.rotation;
        }

        private static bool Find()
        {
            if (animator != null) return true;
            var grab = GameRefs.Grab;
            if (grab == null) return false;
            foreach (var each in grab.GetComponentsInChildren<Animator>(true))
                if (each != null && each.isHuman) { animator = each; break; }
            if (animator == null) return false;
            Upper[0] = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Upper[1] = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Lower[0] = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Lower[1] = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            Feet[0] = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Feet[1] = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Toes[0] = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            Toes[1] = animator.GetBoneTransform(HumanBodyBones.RightToes);
            Plugin.Log.LogInfo($"Magnetic boots: legs {(Upper[0] != null ? Upper[0].name : "none")}, {(Lower[0] != null ? Lower[0].name : "none")}, {(Feet[0] != null ? Feet[0].name : "none")}, toes {(Toes[0] != null ? Toes[0].name : "none")}");
            return true;
        }

        public static void Release()
        {
            On = Attached = false;
            surface = null;
            surfaceBody = null;
            animator = null;
            legs = 0f;
        }
    }
}
