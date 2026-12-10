using UnityEngine;

namespace ShipbreakerVR
{
    // Magnetic boots (Raik, 2026-12-09, release 0.35.0): X with a free left hand switches them on and off. On, one still
    // flies; once the soles come within Reach of a surface the feet point at, they hold to it: the body turns upright to
    // the surface and stands on it, moving with it.
    // Which surface: the way the feet point comes before how near it is (Raik: close by a wall but turned to the floor,
    // tipped 15 degrees forward, the boots go to the floor, even with the side of the boots against the wall). Rays
    // from the head in a cone around the body's down find surfaces; one counts only if it faces the body within
    // MostTilt, and of those within reach the best facing one wins. Only fixed things: no body, a kinematic one or one of
    // FixedMass at least.
    // Held: the body's speed is the surface's at the feet, plus walking, and the head is drawn to standing height. The
    // surface under the feet is looked for again each step; one turned within Follow of it is followed, the body turning
    // over smoothly (AlignTime). While held the sticks no longer pitch or roll (VrControls): the right stick only turns
    // around the surface's up, the left stick walks.
    // Walking (2026-12-10, Raik: slow, the suit is sluggish): the left stick, along where the head looks, at most
    // WalkSpeed, speeding up and slowing down over a second or so. Edges stop it: where no surface is found ahead under
    // the feet, the walk does not go on that way (Raik's option to walk off with thrust comes later).
    // The legs (2026-12-10, after Raik's mirror picture: knock-kneed, knees together, feet turning with every look):
    // they stand as the model was made to stand (its bind pose: legs a hip's width apart, knees over the feet), on a
    // heading of their own that only turns when the body has turned well away from it (FeetTurnFrom). Held, each foot
    // stays planted where it is on the surface and steps, one at a time and slowly (StepTime), when the body has moved
    // too far from it (walking, turning, leaning); the knee bends towards where the foot points (two bones, the suit's
    // own lengths). The soles from the suit's mesh: its lowest point below the ankle in the bind pose.
    internal static class VrMagBoots
    {
        // Meters at world scale 1.
        private const float Reach = 0.2f;
        private const float LookFurther = 0.6f;
        private const float SoleGuess = 0.08f;
        private const float StepLift = 0.07f;
        private const float StepFrom = 0.16f;
        private const float StepFromStanding = 0.22f;
        private const float AheadForEdge = 0.35f;
        // m/s, m/s².
        public const float WalkSpeed = 0.6f;
        private const float WalkSpeedUp = 0.9f;
        private const float WalkSlowDown = 1.4f;
        private const float StickDeadzone = 0.2f;
        // Degrees.
        public const float MostTilt = 50f;
        private const float Follow = 20f;
        private const float FeetTurnFrom = 35f;
        private const float FeetTurnSpeed = 120f;
        private static readonly float[] Cone = { 0f, 20f, 40f };
        private const int Around = 8;
        // Seconds.
        private const float AlignTime = 0.35f;
        private const float HoldTime = 0.12f;
        private const float LegsTime = 0.3f;
        public const float StepTime = 0.65f;
        private const float StepRest = 0.1f;
        // m/s, kg.
        private const float MostPull = 3f;
        private const float FixedMass = 300f;
        // The legs straight but not locked: the hips this share of the leg's length above the soles.
        private const float Straight = 0.985f;

        public static bool On { get; private set; }
        public static bool Attached { get; private set; }
        public static bool Walking => Attached && walk.sqrMagnitude > 1e-4f;

        private static Collider surface;
        private static Rigidbody surfaceBody;
        private static Vector3 surfaceNormal = Vector3.up;
        private static Vector3 surfacePoint;
        private static Vector3 headOffset;
        private static bool headKnown;
        private static float standHeight = 1.75f;
        private static bool heightKnown;
        private static float legs;
        private static Vector3 walk;
        private static bool edgeTold;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private static int logs;
        private static float nextHeightLog;

        // The skeleton: the game's leg bones, their bind turns (mesh to bone) and where each joint rests in mesh space
        // (the suit's own if it is worn).
        private static Animator animator;
        private static SkinnedMeshRenderer skin;
        private static Transform[] bindBones;
        private static Matrix4x4[] bindPoses;
        private static readonly Transform[] Upper = new Transform[2];
        private static readonly Transform[] Lower = new Transform[2];
        private static readonly Transform[] Feet = new Transform[2];
        private static readonly Transform[] Toes = new Transform[2];
        private static Quaternion meshFrame = Quaternion.identity;
        private static bool frameKnown;
        private static float soleDrop = -1f;
        private static Mesh soleFrom;

        // The feet: where each stands (in the surface's space, so a moving surface carries it), which way it points, and
        // a step under way.
        private struct Foot
        {
            public bool Placed;
            public Vector3 Local;
            public Vector3 Forward;
            public bool Stepping;
            public Vector3 From, To;
            public Vector3 FromForward, ToForward;
            public float T;
        }

        private static readonly Foot[] FootAt = new Foot[2];
        private static Vector3 feetForward;
        private static bool feetKnown;
        private static float stepEnded;

        // Whether a surface counts, by how it faces the body's up: within MostTilt.
        internal static bool Faces(Vector3 normal, Vector3 up) => Vector3.Angle(normal, up) <= MostTilt;

        // Of two surfaces, which the boots take: the better facing one, nearness only between alike ones.
        internal static float Score(Vector3 normal, Vector3 up, float soleDistance, float reach) =>
            Vector3.Dot(normal.normalized, up.normalized) - 0.05f * Mathf.Clamp01(Mathf.Max(soleDistance, 0f) / Mathf.Max(reach, 1e-4f));

        // The knee of a leg from hip to ankle with these lengths, bent towards `toward` (where the foot points). An ankle
        // out of reach gets a straight leg towards it.
        internal static Vector3 Knee(Vector3 hip, Vector3 ankle, float thigh, float shin, Vector3 toward)
        {
            var line = ankle - hip;
            var d = line.magnitude;
            if (d < 1e-5f) return hip + toward.normalized * thigh;
            var dir = line / d;
            if (d >= thigh + shin) return hip + dir * thigh;
            d = Mathf.Max(d, Mathf.Abs(thigh - shin) + 1e-4f);
            var along = (thigh * thigh - shin * shin + d * d) / (2f * d);
            var across = Mathf.Sqrt(Mathf.Max(thigh * thigh - along * along, 0f));
            var bend = toward - dir * Vector3.Dot(toward, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.Cross(dir, Vector3.right).sqrMagnitude > 1e-6f ? Vector3.Cross(dir, Vector3.right) : Vector3.Cross(dir, Vector3.forward);
            return hip + dir * along + bend.normalized * across;
        }

        // Where a stepping foot is, part `t` of the way: eased along, lifted in an arc.
        internal static Vector3 StepPoint(Vector3 from, Vector3 to, Vector3 up, float lift, float t)
        {
            t = Mathf.Clamp01(t);
            var eased = t * t * (3f - 2f * t);
            return Vector3.Lerp(from, to, eased) + up * (lift * Mathf.Sin(t * Mathf.PI));
        }

        // The stick to a walking velocity along the surface: forward where the head looks, at most `most`.
        internal static Vector3 WalkWanted(Vector2 stick, Vector3 forward, Vector3 right, float most, float deadzone)
        {
            var size = stick.magnitude;
            if (size <= deadzone) return Vector3.zero;
            var share = Mathf.Clamp01((size - deadzone) / (1f - deadzone));
            var way = forward * stick.y + right * stick.x;
            return way.sqrMagnitude > 1e-8f ? way.normalized * (most * share) : Vector3.zero;
        }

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
            if (logs++ < 80) Plugin.Log.LogInfo($"Magnetic boots: {(on ? "on" : "off")} ({why}), standing height {standHeight:0.00}{(heightKnown ? "" : " (a guess until the legs are found)")}, soles {(soleDrop >= 0f ? $"{soleDrop * 100f:0} cm below the ankles" : "not yet measured")}");
        }

        private static void Detach(string why)
        {
            if (!Attached) return;
            Attached = false;
            surface = null;
            surfaceBody = null;
            walk = Vector3.zero;
            FootAt[0].Placed = FootAt[1].Placed = false;
            FootAt[0].Stepping = FootAt[1].Stepping = false;
            if (logs++ < 80) Plugin.Log.LogInfo($"Magnetic boots: let go ({why})");
        }

        // From VrFrame, each physics step.
        public static void FixedUpdate()
        {
            if (!On) return;
            var player = VrToolCollide.Player();
            var vr = VrCamera.Instance;
            if (player == null || vr == null || !headKnown) return;
            // Climbing holds the body itself.
            if (VrClimb.TryGetHold(VrInput.Left, out _) || VrClimb.TryGetHold(VrInput.Right, out _))
            {
                walk = Vector3.zero;
                return;
            }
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
                    walk = Vector3.zero;
                    edgeTold = false;
                    VrInput.Left.Buzz(0.7f, 0.08f);
                    VrInput.Right.Buzz(0.7f, 0.08f);
                    if (logs++ < 80) Plugin.Log.LogInfo($"Magnetic boots: hold to '{VrUtil.Path(hit.collider.transform)}' ({(hit.rigidbody != null ? $"{hit.rigidbody.mass:0} kg" : "fixed")}), soles {sole * 100f:0} cm off, surface {Vector3.Angle(hit.normal, up):0}° off the body's up; {SeenAgainst(hit)}");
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
            Walk(player, head, scale, Time.fixedDeltaTime);
            var ground = surfaceBody != null ? surfaceBody.GetPointVelocity(surfacePoint) : Vector3.zero;
            var height = Vector3.Dot(head - surfacePoint, surfaceNormal);
            var pull = Mathf.Clamp((standHeight - height) / HoldTime, -MostPull * scale, MostPull * scale);
            player.velocity = ground + surfaceNormal * pull + walk;
        }

        // The left stick walks: along where the head looks, flattened onto the surface; slowly up to speed and down again.
        private static void Walk(Rigidbody player, Vector3 head, float scale, float dt)
        {
            var cam = LynxCameraController.MainCameraTransform;
            var forward = cam != null ? Vector3.ProjectOnPlane(cam.forward, surfaceNormal) : Vector3.zero;
            if (forward.sqrMagnitude < 0.04f && cam != null) forward = Vector3.ProjectOnPlane(cam.up, surfaceNormal);
            var wanted = Vector3.zero;
            if (forward.sqrMagnitude > 1e-6f && VrInput.Left.Valid)
            {
                forward.Normalize();
                var right = Vector3.Cross(surfaceNormal, forward);
                wanted = WalkWanted(VrInput.Left.Stick, forward, right, WalkSpeed * scale, StickDeadzone);
            }
            var rate = (wanted.sqrMagnitude >= walk.sqrMagnitude ? WalkSpeedUp : WalkSlowDown) * scale * dt;
            walk = Vector3.MoveTowards(walk, wanted, rate);
            walk = Vector3.ProjectOnPlane(walk, surfaceNormal);
            if (walk.sqrMagnitude < 1e-6f) return;
            // An edge ahead: no surface under where the feet would go.
            var ahead = head + walk.normalized * (AheadForEdge * scale);
            if (Nearest(player, ahead, -surfaceNormal, standHeight + LookFurther * scale, out var hit) && Fixed(hit.rigidbody)
                && Vector3.Angle(hit.normal, surfaceNormal) <= Follow && Vector3.Dot(head - hit.point, surfaceNormal) < standHeight + Reach * scale)
            {
                edgeTold = false;
                return;
            }
            walk = Vector3.zero;
            if (!edgeTold)
            {
                edgeTold = true;
                VrInput.Left.Buzz(0.3f, 0.05f);
                if (logs++ < 80) Plugin.Log.LogInfo("Magnetic boots: an edge ahead, the walk stops there");
            }
        }

        // For the log: how far the surface the rays hit lies from what is drawn there, along its normal.
        private static string SeenAgainst(RaycastHit hit)
        {
            var drawn = hit.collider.GetComponentInParent<Renderer>();
            if (drawn == null) return "nothing drawn on that collider";
            var b = drawn.bounds;
            var n = hit.normal;
            var top = Vector3.Dot(b.center - hit.point, n) + Mathf.Abs(b.extents.x * n.x) + Mathf.Abs(b.extents.y * n.y) + Mathf.Abs(b.extents.z * n.z);
            return $"drawn by '{drawn.name}', whose box reaches {top * 100f:0} cm above the hit along its normal";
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
            var root = player != null ? player.transform.root : null;
            for (var i = 0; i < count; i++)
            {
                var collider = Hits[i].collider;
                if (collider == null || (root != null && collider.transform.root == root) || VrLooseTools.Owns(collider)) continue;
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

        // From VrFrame, after the torso: the legs, standing or stepping; and the standing height from them.
        public static void LateUpdate()
        {
            var dt = Time.deltaTime;
            legs = Mathf.MoveTowards(legs, On && VrXr.IsRunning ? 1f : 0f, dt / LegsTime);
            var vr = VrCamera.Instance;
            if (legs <= 0f || vr == null || !Find())
            {
                feetKnown = false;
                return;
            }
            var cam = LynxCameraController.MainCameraTransform;
            var up = Attached ? surfaceNormal : vr.Playspace * Vector3.up;
            Turn(vr, up, cam, dt);
            VrSuitLocal.UpdateJoints();
            var scale = VrCamera.WorldScale;
            var hipMid = Vector3.zero;
            var hipRestMid = Vector3.zero;
            for (var i = 0; i < 2; i++)
            {
                Joint(Upper[i], out var rest, out var now);
                hipMid += now * 0.5f;
                hipRestMid += rest * 0.5f;
            }
            // The standing height: the head above the hips now, the hips above the soles in the bind pose.
            if (cam != null && Joint(Upper[0], out var hipRest, out _) && Joint(Feet[0], out var ankleRest, out _))
            {
                var unit = MeshToWorld(Upper[0]);
                var legLength = Vector3.Dot(hipRest - ankleRest, MeshUp) * unit;
                var sole = Sole(unit);
                var height = Vector3.Dot(cam.position - hipMid, up) + legLength * Straight + sole;
                if (height > 0.8f * scale && height < 2.6f * scale)
                {
                    if (!heightKnown && logs++ < 80) Plugin.Log.LogInfo($"Magnetic boots: standing height {height / scale:0.00} (head {Vector3.Dot(cam.position - hipMid, up) / scale:0.00} above the hips, legs {legLength / scale:0.00}, soles {sole / scale * 100f:0} cm)");
                    standHeight = heightKnown ? Mathf.Lerp(standHeight, height, 1f - Mathf.Exp(-dt * 4f)) : height;
                    heightKnown = true;
                }
            }
            for (var i = 0; i < 2; i++)
            {
                if (Attached) Plant(i, up, scale, dt);
                Leg(i, up, scale);
            }
            if (Attached && Time.unscaledTime >= nextHeightLog && logs < 80 && Feet[0] != null)
            {
                nextHeightLog = Time.unscaledTime + 10f;
                var sole = Sole(MeshToWorld(Feet[0]));
                var soles = (Feet[0].position + Feet[1].position) * 0.5f;
                logs++;
                Plugin.Log.LogInfo($"Magnetic boots: ankles {Vector3.Dot(soles - surfacePoint, surfaceNormal) / scale * 100f:0} cm above the surface (soles {sole / scale * 100f:0} cm below them), walking {walk.magnitude / scale:0.00} m/s");
            }
        }

        // The feet's heading: where the body faces (VrTorso, which takes its time and a dead zone itself), followed only
        // once it is FeetTurnFrom away, then at FeetTurnSpeed.
        private static void Turn(VrCamera vr, Vector3 up, Transform cam, float dt)
        {
            var body = VrTorso.Upright ? vr.Playspace * Quaternion.AngleAxis(VrTorso.Heading, Vector3.up) * Vector3.forward
                : cam != null ? cam.forward : vr.Playspace * Vector3.forward;
            body = Vector3.ProjectOnPlane(body, up);
            if (body.sqrMagnitude < 1e-4f && cam != null) body = Vector3.ProjectOnPlane(-cam.up, up);
            if (body.sqrMagnitude < 1e-6f) return;
            body.Normalize();
            if (!feetKnown)
            {
                feetForward = body;
                feetKnown = true;
                return;
            }
            feetForward = Vector3.ProjectOnPlane(feetForward, up);
            if (feetForward.sqrMagnitude < 1e-6f) feetForward = body;
            feetForward.Normalize();
            var off = Vector3.Angle(feetForward, body);
            // Walking, the feet go the walk's way as the body does; standing, only once turned well away.
            if (off > FeetTurnFrom || (Walking && off > 5f) || turningFeet)
            {
                turningFeet = off > 2f;
                feetForward = Vector3.RotateTowards(feetForward, body, FeetTurnSpeed * Mathf.Deg2Rad * dt, 0f);
            }
        }

        private static bool turningFeet;

        // A planted foot stays; once the body has moved too far from it and the other foot stands, it steps, slowly.
        private static void Plant(int i, Vector3 up, float scale, float dt)
        {
            ref var foot = ref FootAt[i];
            var home = Home(i, up, scale);
            var on = surface != null ? surface.transform : null;
            if (!foot.Placed)
            {
                foot.Placed = true;
                foot.Stepping = false;
                foot.Local = on != null ? on.InverseTransformPoint(home) : home;
                foot.Forward = feetForward;
                return;
            }
            if (foot.Stepping)
            {
                foot.T += dt / StepTime;
                if (foot.T >= 1f)
                {
                    foot.Stepping = false;
                    foot.Local = on != null ? on.InverseTransformPoint(foot.To) : foot.To;
                    foot.Forward = foot.ToForward;
                    stepEnded = Time.time;
                }
                return;
            }
            var at = on != null ? on.TransformPoint(foot.Local) : foot.Local;
            // Kept on the surface's plane, so a planted foot does not sink or float as the surface is followed.
            at -= up * Vector3.Dot(at - surfacePoint, up);
            var ahead = home + walk * (StepTime * 0.6f);
            var other = FootAt[1 - i];
            var far = Vector3.Distance(at, ahead) > (Walking ? StepFrom : StepFromStanding) * scale || Vector3.Angle(foot.Forward, feetForward) > FeetTurnFrom * 0.8f;
            if (!far || other.Stepping || Time.time - stepEnded < StepRest) return;
            // The one further from where it should be goes first.
            var otherAt = on != null && other.Placed ? on.TransformPoint(other.Local) : other.Local;
            if (other.Placed && Vector3.Distance(otherAt, Home(1 - i, up, scale) + walk * (StepTime * 0.6f)) > Vector3.Distance(at, ahead) + 0.02f * scale) return;
            foot.Stepping = true;
            foot.T = 0f;
            foot.From = at;
            foot.To = OnSurface(ahead, up, scale);
            foot.FromForward = foot.Forward;
            foot.ToForward = feetForward;
        }

        // Where a foot stands at rest: below its hip as in the model's bind pose, on the surface.
        private static Vector3 Home(int i, Vector3 up, float scale)
        {
            Joint(Upper[i], out var hipRest, out var hipNow);
            Joint(Feet[i], out var ankleRest, out _);
            var rest = Rest(up, feetForward);
            var ankle = hipNow + rest * (hipRest - ankleRest) * -1f * MeshToWorld(Upper[i]);
            return ankle - up * Vector3.Dot(ankle - surfacePoint, up);
        }

        // A point moved onto the surface found under it, or onto the surface's plane.
        private static Vector3 OnSurface(Vector3 point, Vector3 up, float scale)
        {
            if (Nearest(VrToolCollide.Player(), point + up * (0.3f * scale), -up, 0.6f * scale, out var hit) && Fixed(hit.rigidbody) && Vector3.Angle(hit.normal, up) <= Follow)
                return hit.point;
            return point - up * Vector3.Dot(point - surfacePoint, up);
        }

        // One leg: flying, straight as in the bind pose; held, from the hip to its planted (or stepping) foot.
        private static void Leg(int i, Vector3 up, float scale)
        {
            if (Upper[i] == null || Lower[i] == null || Feet[i] == null) return;
            if (!Attached || !FootAt[i].Placed)
            {
                var rest = Rest(up, feetForward);
                Set(Upper[i], rest);
                Set(Lower[i], rest);
                Set(Feet[i], rest);
                if (Toes[i] != null) Set(Toes[i], rest);
                return;
            }
            ref var foot = ref FootAt[i];
            Vector3 sole;
            Vector3 forward;
            if (foot.Stepping)
            {
                sole = StepPoint(foot.From, foot.To, up, StepLift * scale, foot.T);
                forward = Vector3.Slerp(foot.FromForward, foot.ToForward, Mathf.Clamp01(foot.T));
            }
            else
            {
                var on = surface != null ? surface.transform : null;
                sole = on != null ? on.TransformPoint(foot.Local) : foot.Local;
                sole -= up * Vector3.Dot(sole - surfacePoint, up);
                forward = foot.Forward;
            }
            forward = Vector3.ProjectOnPlane(forward, up);
            if (forward.sqrMagnitude < 1e-6f) forward = feetForward;
            forward.Normalize();
            var frame = Rest(up, forward);
            Joint(Upper[i], out var hipRest, out var hip);
            Joint(Lower[i], out var kneeRest, out _);
            Joint(Feet[i], out var ankleRest, out _);
            var unit = MeshToWorld(Upper[i]);
            var thighRest = (kneeRest - hipRest) * unit;
            var shinRest = (ankleRest - kneeRest) * unit;
            var ankle = sole + up * Sole(unit);
            var knee = Knee(hip, ankle, thighRest.magnitude, shinRest.magnitude, forward);
            var thighTurn = Quaternion.FromToRotation(frame * thighRest, knee - hip) * frame;
            var shinTurn = Quaternion.FromToRotation(frame * shinRest, ankle - knee) * frame;
            Set(Upper[i], thighTurn);
            Set(Lower[i], shinTurn);
            Set(Feet[i], frame);
            if (Toes[i] != null) Set(Toes[i], frame);
        }

        // The turn that takes the model's mesh to stand on `up`, facing `forward`.
        private static Quaternion Rest(Vector3 up, Vector3 forward) =>
            Quaternion.LookRotation(forward, up) * Quaternion.Inverse(meshFrame);

        private static Vector3 MeshUp => meshFrame * Vector3.up;

        // A bone turned so the mesh around it is turned by `turn` from the bind pose, by the legs' blend.
        private static void Set(Transform bone, Quaternion turn)
        {
            var index = System.Array.IndexOf(bindBones, bone);
            if (index < 0) return;
            var wanted = turn * bindPoses[index].inverse.rotation;
            bone.rotation = Quaternion.Slerp(bone.rotation, wanted, legs);
        }

        // Where a leg joint rests in mesh space and is now in the world: the suit's own joint if it is worn, else the
        // game's bone.
        private static bool Joint(Transform bone, out Vector3 rest, out Vector3 now)
        {
            rest = now = Vector3.zero;
            if (bone == null) return false;
            if (VrSuitLocal.TryJoint(bone, out rest, out now)) return true;
            var index = System.Array.IndexOf(bindBones, bone);
            if (index < 0) return false;
            rest = bindPoses[index].inverse.GetColumn(3);
            now = bone.position;
            return true;
        }

        // World meters per mesh unit at this bone.
        private static float MeshToWorld(Transform bone)
        {
            var index = System.Array.IndexOf(bindBones, bone);
            if (index < 0) return 1f;
            return (bone.localToWorldMatrix * bindPoses[index]).lossyScale.y;
        }

        // How far the soles are below the ankles, in world meters: from the visible body's mesh (its lowest point in the
        // bind pose) once, else a guess.
        private static float Sole(float unit)
        {
            var suit = VrSuitLocal.BodyRenderer;
            var mesh = suit != null ? suit.sharedMesh : skin != null ? skin.sharedMesh : null;
            if (mesh != null && mesh != soleFrom)
            {
                soleFrom = mesh;
                soleDrop = -1f;
                if (mesh.isReadable && Joint(Feet[0], out var ankleRest, out _))
                {
                    var lowest = float.MaxValue;
                    var upMesh = MeshUp;
                    foreach (var v in mesh.vertices) lowest = Mathf.Min(lowest, Vector3.Dot(v, upMesh));
                    var drop = Vector3.Dot(ankleRest, upMesh) - lowest;
                    if (drop > 0f && drop < 0.3f) soleDrop = drop;
                    if (logs++ < 80) Plugin.Log.LogInfo($"Magnetic boots: soles {(soleDrop >= 0f ? $"{soleDrop * 100f:0}" : "?")} (mesh units, ×{unit:0.00}) below the ankles, from '{mesh.name}'");
                }
            }
            return (soleDrop >= 0f ? soleDrop * unit : SoleGuess * VrCamera.WorldScale);
        }

        private static bool Find()
        {
            if (animator != null && bindBones != null && frameKnown) return true;
            var grab = GameRefs.Grab;
            if (grab == null) return false;
            animator = null;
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
            // The game's own skinned body (not one of ours) gives the bind pose.
            skin = null;
            var most = 0;
            foreach (var each in grab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (each == null || each.sharedMesh == null || each.name.StartsWith("ShipbreakerVR")) continue;
                var bones = each.bones;
                if (bones == null || System.Array.IndexOf(bones, Upper[0]) < 0 || System.Array.IndexOf(bones, Feet[0]) < 0) continue;
                if (bones.Length <= most) continue;
                most = bones.Length;
                skin = each;
            }
            if (skin == null)
            {
                Plugin.Log.LogWarning("Magnetic boots: no skinned body with the leg bones, the legs stay as the game has them");
                animator = null;
                return false;
            }
            bindBones = skin.bones;
            bindPoses = skin.sharedMesh.bindposes;
            // The mesh's own up and forward in the bind pose: hips above the ankles, toes ahead of them.
            var hips = (Rest(Upper[0]) + Rest(Upper[1])) * 0.5f;
            var ankles = (Rest(Feet[0]) + Rest(Feet[1])) * 0.5f;
            var upMesh = (hips - ankles).normalized;
            var toes = Toes[0] != null && Toes[1] != null ? (Rest(Toes[0]) + Rest(Toes[1])) * 0.5f : ankles + Vector3.forward;
            var forwardMesh = Vector3.ProjectOnPlane(toes - ankles, upMesh);
            if (forwardMesh.sqrMagnitude < 1e-8f) forwardMesh = Vector3.ProjectOnPlane(Vector3.forward, upMesh);
            meshFrame = Quaternion.LookRotation(forwardMesh.normalized, upMesh);
            frameKnown = true;
            Plugin.Log.LogInfo($"Magnetic boots: legs {Upper[0]?.name}, {Lower[0]?.name}, {Feet[0]?.name}, toes {Toes[0]?.name ?? "none"}; bind pose from '{skin.name}', the mesh's up {upMesh}, forward {forwardMesh.normalized}, hips {Vector3.Distance(Rest(Upper[0]), Rest(Upper[1])) * 100f:0} and ankles {Vector3.Distance(Rest(Feet[0]), Rest(Feet[1])) * 100f:0} units·100 apart");
            return true;
        }

        private static Vector3 Rest(Transform bone)
        {
            var index = System.Array.IndexOf(bindBones, bone);
            return index >= 0 ? (Vector3)bindPoses[index].inverse.GetColumn(3) : Vector3.zero;
        }

        public static void Release()
        {
            On = Attached = false;
            surface = null;
            surfaceBody = null;
            animator = null;
            skin = null;
            bindBones = null;
            bindPoses = null;
            frameKnown = false;
            soleFrom = null;
            legs = 0f;
            walk = Vector3.zero;
            feetKnown = false;
            FootAt[0] = FootAt[1] = default;
        }
    }
}
