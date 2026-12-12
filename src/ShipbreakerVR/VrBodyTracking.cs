using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace ShipbreakerVR
{
    // Experimental (Raik, 2026-12-05, after the same in his Titanfall 2 setup): the headset's body tracking tells where
    // the real chest points and how the body is bent, and the suit's body takes that instead of guessing its heading
    // from the head and the hands (VrTorso). The data is the OpenXR extension XR_FB_body_tracking (a Quest's upper body
    // estimate; Virtual Desktop's runtime offers it, the only setup it was tried with): asked for when the OpenXR
    // instance is made (VrBodyTrackingFeature, added before the loader starts, only with Experimente/Koerpertracking
    // on, so switching it on needs a restart of the game), one body tracker per session, its joints read once a frame
    // at the last frame's display time, in the tracking space the controllers are in.
    // Without the extension or the data everything is as before.
    internal static class VrBodyTracking
    {
        // The switch: VR options, Physics, Experimental (VrSettings.BodyTracking). Off takes effect at once; on needs
        // the extension, which is asked for at the game's start (VrXr).
        public static bool Wanted => VrSettings.BodyTracking != null && VrSettings.BodyTracking.Value;
        // The arms too (VrSettings.BodyTrackingArms, its own switch under it, off by default): the suit's elbows bend
        // the way the real ones do (VrHands.Elbow). Takes effect at once.
        public static bool ArmsWanted => Wanted && VrSettings.BodyTrackingArms != null && VrSettings.BodyTrackingArms.Value;

        private const int Chest = 5;
        private const int Head = 7;
        private const int Hips = 1;
        private const int Neck = 6;
        private const int LeftArm = 10;
        private const int RightArm = 15;
        // The forearm joints: their place is the elbow; the wrist's twist joint is at the wrist (XR_FB_body_tracking).
        private const int LeftLower = 11;
        private const int LeftTwist = 12;
        private const int RightLower = 16;
        private const int RightTwist = 17;
        // The index fingers' joints, from the knuckle's base to the tip (metacarpal, proximal, intermediate, distal, tip):
        // the body's joints go on into the hands, as the headset shows them on the controllers.
        private const int LeftIndex = 24;
        private const int RightIndex = 50;
        // What is read of the runtime's joints: all of them (the hands' are the last).
        private const int Asked = 70;
        // The chest's own heading is followed over this time, in seconds (it jitters a little, and the chest turns
        // slowly); how the joints' space lies against the headset's is followed far more slowly.
        private const float Smooth = 0.15f;
        private const float SpaceSmooth = 1.5f;

        private static readonly Vector3[] Forward = new Vector3[Asked];
        private static readonly Vector3[] Place = new Vector3[Asked];
        private static readonly bool[] Valid = new bool[Asked];
        private static float body;
        private static float space;
        // The spine, from the hips up to the neck, in the headset's tracking space (a unit direction), and whether known.
        private static Vector3 spine = Vector3.up;
        private static bool spineKnown;
        // Standing straight the line from the hips to the neck is not quite plumb: up to LeanFrom degrees of its tilt
        // are nothing, from LeanFull on all of it bends the body, in between it comes in smoothly; at most LeanMost.
        // Until 2026-12-11 the first 8 degrees were taken off every tilt. Raik's pictures of that day, bending on the
        // magnetic boots: the tracked spine 19, 33 and 35 degrees to the side with the head 22, 33 and 32 cm beside
        // the tracked hips, which stayed where they were (0.92 to 0.96 m up) - the estimate is good; standing he
        // measured -5 to 0 degrees. With 8 degrees less the suit's hips went 7 to 12 cm along with the head.
        private const float LeanFrom = 4f;
        private const float LeanFull = 12f;
        // To the chest's side the tilt counts sooner (Raik, 2026-12-11, after the first try: "the bend to the side can
        // begin a few degrees earlier, really at a few degrees, if the sensors manage"): standing straight the spine
        // was 0 to 3 degrees to a side in his pictures, where forward it was -5 to 0.
        private const float SideFrom = 1f;
        private const float SideFull = 5f;
        private const float LeanMost = 75f;
        private static bool known;
        private static int frame = -10;
        // Arms (Raik, 2026-12-06: "the Quest really sees the elbows"): which way each elbow stands off the line from
        // its shoulder to its wrist, in the headset's tracking space (a unit direction), and how clearly (0 with the arm
        // straight, where that way is no way at all, 1 bent ElbowClear or more); [0] left, [1] right. Only the way is
        // taken, not the place: the suit's arms have their own lengths and the hands stay on the controllers.
        private static readonly Vector3[] elbow = { Vector3.down, Vector3.down };
        private static readonly float[] elbowClear = new float[2];
        private static readonly bool[] elbowKnown = new bool[2];
        private static readonly float[] upperLength = new float[2];
        private static readonly float[] lowerLength = new float[2];
        // The elbow stands this far off the line before its way counts at all, and this far for all of it, in meters.
        private const float ElbowLoose = 0.02f;
        private const float ElbowClear = 0.06f;
        // Followed over this time, in seconds: quick enough for a swung arm, slow enough for the estimate's jitter
        // (0.08 s first; Raik, 2026-12-06: "works really well, only the arms are a little too slow").
        private const float ElbowSmooth = 0.05f;
        private static float logAt;
        private static int logs;

        // From VrFrame, once a frame.
        // The chest's heading is taken from where the two shoulders are (the line through the upper arms' joints): places
        // have no axes to get wrong, and the chest joint's own forward stood some 25 to 30 degrees beside the head's with
        // Raik standing straight (here and in his Titanfall measurement). It is taken as it is in the joints' space, and
        // only how that space lies against the headset's (the head joint against the headset, which hardly changes) is
        // added, followed slowly. First the chest was reckoned as the headset's heading plus a smoothed turn of chest
        // against head: turning the head, the body came along for a moment and then went back (Raik), as the headset's
        // heading was this frame's and the smoothed turn still the old one.
        public static void Update()
        {
            var vr = VrCamera.Instance;
            if (!VrXr.IsRunning || !Wanted || vr == null || !VrBodyTrackingFeature.Locate(Forward, Place, Valid, out var confidence)
                || !Valid[Head] || !Valid[LeftArm] || !Valid[RightArm]
                || !Heading(Vector3.Cross(Place[RightArm] - Place[LeftArm], Vector3.up), out var shoulders)
                || !Heading(Forward[Head], out var headJoint) || !Heading(vr.HeadRotation * Vector3.forward, out var headset))
            {
                if (Time.frameCount - frame > 30) known = false;
                return;
            }
            var dt = Time.unscaledDeltaTime;
            var lies = Mathf.DeltaAngle(headJoint, headset);
            space = known ? Mathf.LerpAngle(space, lies, 1f - Mathf.Exp(-dt / SpaceSmooth)) : lies;
            var chest = shoulders + space;
            body = known ? Mathf.LerpAngle(body, chest, 1f - Mathf.Exp(-dt / Smooth)) : chest;
            // Bent forward (Raik, 2026-12-05: "that I bend forward to look down, and the standing point stays at the feet"):
            // where the neck is from the hips.
            if (Valid[Hips] && Valid[Neck] && (Place[Neck] - Place[Hips]).sqrMagnitude > 0.01f)
            {
                var up = Quaternion.AngleAxis(space, Vector3.up) * (Place[Neck] - Place[Hips]).normalized;
                spine = spineKnown ? Vector3.Slerp(spine, up, 1f - Mathf.Exp(-dt / Smooth)).normalized : up;
                spineKnown = true;
            }
            else spineKnown = false;
            Arm(0, LeftArm, LeftLower, LeftTwist, dt);
            Arm(1, RightArm, RightLower, RightTwist, dt);
            known = true;
            frame = Time.frameCount;
            Index(0, LeftIndex, VrInput.Left.TriggerValue);
            Index(1, RightIndex, VrInput.Right.TriggerValue);
            if (logs < 80 && Time.unscaledTime >= logAt)
            {
                logs++;
                logAt = Time.unscaledTime + (logs < 15 ? 2f : 10f);
                var joint = Valid[Chest] && Heading(Forward[Chest], out var byJoint) ? $"{Mathf.DeltaAngle(shoulders, byJoint):0}°" : "-";
                Plugin.Log.LogInfo($"Body tracking: chest {Mathf.DeltaAngle(headset, body):0}° from the headset's heading by the shoulders (the chest joint's own forward {joint} beside that), "
                    + $"the joints' space {space:0.0}° against the headset's (now {lies:0.0}°), confidence {confidence:0.00}, shoulders {(Place[RightArm] - Place[LeftArm]).magnitude * 100f:0} cm apart, "
                    + $"head {Place[Head].y:0.00} m, hips {(Valid[Hips] ? Place[Hips].y.ToString("0.00") : "-")} m, the spine {(spineKnown ? $"{Vector3.Angle(Vector3.up, spine):0}° off plumb" : "unknown")}, "
                    + $"elbows {Elbows(0)} / {Elbows(1)}{(ArmsWanted ? "" : " (not used)")}");
            }
        }

        // One arm's elbow, from its upper arm's joint (the shoulder), its forearm's (the elbow) and its wrist's twist.
        private static void Arm(int side, int upper, int lower, int twist, float dt)
        {
            if (!Valid[upper] || !Valid[lower] || !Valid[twist])
            {
                elbowKnown[side] = false;
                return;
            }
            var turn = Quaternion.AngleAxis(space, Vector3.up);
            var shoulder = Place[upper];
            var along = Place[twist] - shoulder;
            upperLength[side] = (Place[lower] - shoulder).magnitude;
            lowerLength[side] = (Place[twist] - Place[lower]).magnitude;
            if (along.sqrMagnitude < 0.01f)
            {
                elbowKnown[side] = false;
                return;
            }
            var off = Vector3.ProjectOnPlane(Place[lower] - shoulder, along.normalized);
            var clear = Mathf.InverseLerp(ElbowLoose, ElbowClear, off.magnitude);
            var ease = 1f - Mathf.Exp(-dt / ElbowSmooth);
            if (off.sqrMagnitude > 1e-6f)
            {
                var way = turn * off.normalized;
                elbow[side] = elbowKnown[side] ? Vector3.Slerp(elbow[side], way, ease).normalized : way;
            }
            elbowClear[side] = elbowKnown[side] ? Mathf.Lerp(elbowClear[side], clear, ease) : clear;
            elbowKnown[side] = true;
        }

        private static string Elbows(int side) => elbowKnown[side]
            ? $"{(side == 0 ? "left" : "right")} arm {upperLength[side] * 100f:0}+{lowerLength[side] * 100f:0} cm, bent {elbowClear[side]:0.00}"
            : $"{(side == 0 ? "left" : "right")} unknown";

        // Which way the real elbow stands off the line from shoulder to wrist, in the headset's tracking space, and how
        // much that way counts (0 to 1: the arm straight, its way is a guess). False without fresh data or with the
        // arms' switch off.
        public static bool TryElbow(bool left, out Vector3 way, out float clear)
        {
            var side = left ? 0 : 1;
            way = elbow[side];
            clear = elbowClear[side];
            return ArmsWanted && known && elbowKnown[side] && Time.frameCount - frame <= 30;
        }

        // The body's heading by the real chest (degrees around the tracking space's up, as VrTorso counts them). False
        // without fresh data.
        public static bool TryHeading(out float heading)
        {
            heading = body;
            return known && Wanted && Time.frameCount - frame <= 30;
        }

        // How far the real body leans to the chest's right, in degrees (negative: to its left), for leaning to roll
        // (LeanRoll, VrControls). False without fresh data.
        public static bool TrySideLean(out float degrees)
        {
            degrees = 0f;
            if (!spineKnown || !known || !Wanted || Time.frameCount - frame > 30) return false;
            degrees = LeanRoll.Side(spine, Quaternion.AngleAxis(body, Vector3.up) * Vector3.right);
            return true;
        }

        // How the body is bent, in the headset's tracking space: the turn from plumb to where the spine points, less
        // what counts as standing straight. Identity without fresh data.
        public static Quaternion Lean()
        {
            if (!Wanted)
            {
                lastLeanAt = -10f;
                return Quaternion.identity;
            }
            if (Fresh)
            {
                lastLean = FreshLean();
                lastLeanAt = Time.unscaledTime;
                return lastLean;
            }
            // The data gone (a gap in the tracking): the last lean stays for LeanHold and then fades over LeanFade,
            // instead of the body standing upright at once (the hips jumped below the head; bent far forward on the
            // magnetic boots a knee could go down for a moment).
            var kept = Kept(Time.unscaledTime - lastLeanAt);
            return kept <= 0f ? Quaternion.identity : Quaternion.Slerp(Quaternion.identity, lastLean, kept);
        }

        private const float LeanHold = 0.5f;
        private const float LeanFade = 0.5f;
        private static Quaternion lastLean = Quaternion.identity;
        private static float lastLeanAt = -10f;
        private static bool Fresh => spineKnown && known && Time.frameCount - frame <= 30;

        // The body tracking tells how the body is bent, now or until a moment ago (then nothing else guesses it).
        public static bool Tells => Wanted && (Fresh || Time.unscaledTime - lastLeanAt < LeanHold + LeanFade);

        // How much of the last lean is kept this long after the data went, 1 to 0.
        internal static float Kept(float age) => age <= LeanHold ? 1f : Mathf.Clamp01(1f - (age - LeanHold) / LeanFade);

        private static Quaternion FreshLean()
        {
            var angle = Vector3.Angle(Vector3.up, spine);
            var towards = spine;
            var bent = LeanAngle(angle);
            // Forward and to the chest's side each with its own way in (not bent past level: then as one).
            if (spine.y > 0.2f)
            {
                var turn = Quaternion.AngleAxis(body, Vector3.up);
                var ahead = turn * Vector3.forward;
                var right = turn * Vector3.right;
                var forward = Soft(Mathf.Atan2(Vector3.Dot(spine, ahead), spine.y) * Mathf.Rad2Deg, LeanFrom, LeanFull);
                var side = Soft(Mathf.Atan2(Vector3.Dot(spine, right), spine.y) * Mathf.Rad2Deg, SideFrom, SideFull);
                towards = Vector3.up + ahead * Mathf.Tan(forward * Mathf.Deg2Rad) + right * Mathf.Tan(side * Mathf.Deg2Rad);
                bent = Mathf.Min(Vector3.Angle(Vector3.up, towards), LeanMost);
            }
            if (bent <= 0.01f) return Quaternion.identity;
            var axis = Vector3.Cross(Vector3.up, towards);
            if (axis.sqrMagnitude < 1e-8f) return Quaternion.identity;
            return Quaternion.AngleAxis(bent, axis.normalized);
        }

        // A tilt of `angle` degrees (either way) as it counts: nothing up to `from`, all of it from `full` on.
        internal static float Soft(float angle, float from, float full) =>
            angle * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, full, Mathf.Abs(angle)));

        // By how many degrees a spine tilted by `angle` bends the body.
        internal static float LeanAngle(float angle) =>
            Mathf.Min(angle * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LeanFrom, LeanFull, angle)), LeanMost);

        // The index finger held out, from the body tracking's finger joints (Raik, 2026-12-13: "in the Quest's own menu I
        // see the finger shown as it is measured; that works, but it is not carried into the game: it takes the finger
        // out but does not take it back without the trigger pulled. Perhaps only a finger stretched very far out is
        // the index finger, and everything below that is the curled one"). The trigger's touch sensor, all the mod had,
        // tells of a lying finger only for a fraction of a second over Virtual Desktop (his logs of 2026-12-12: touches
        // 0.1 to 0.7 s long with the finger staying on). The body's joints carry the finger as the headset poses it.
        // How far it is curled is the sum of the bends between its four segments (Curl). What "out" and "lying" are in
        // degrees is learned: the least curl seen, and the most seen without the trigger pulled; once they are CurlSpan
        // apart, the finger is out below OutShare of the way from least to most and in again above InShare.
        private const float CurlSpan = 25f;
        private const float OutShare = 0.3f;
        private const float InShare = 0.5f;
        private static readonly float[] IndexCurl = new float[2];
        private static readonly float[] CurlLeast = { 999f, 999f };
        private static readonly float[] CurlMost = { -1f, -1f };
        private static readonly bool[] IndexIsOut = new bool[2];
        private static readonly int[] IndexFrame = { -100, -100 };

        private static void Index(int hand, int first, float trigger)
        {
            for (var j = 0; j < 5; j++)
                if (!Valid[first + j]) return;
            var curl = Curl(Place[first], Place[first + 1], Place[first + 2], Place[first + 3], Place[first + 4]);
            IndexCurl[hand] = IndexFrame[hand] < 0 ? curl : Mathf.Lerp(IndexCurl[hand], curl, 0.5f);
            IndexFrame[hand] = Time.frameCount;
            CurlLeast[hand] = Mathf.Min(CurlLeast[hand], IndexCurl[hand]);
            if (trigger < 0.05f) CurlMost[hand] = Mathf.Max(CurlMost[hand], IndexCurl[hand]);
            IndexIsOut[hand] = IndexOutBy(IndexCurl[hand], CurlLeast[hand], CurlMost[hand], IndexIsOut[hand]);
        }

        // How far a finger is curled, in degrees: the bends between its segments from the knuckle's base to the tip.
        internal static float Curl(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 e) =>
            Vector3.Angle(b - a, c - b) + Vector3.Angle(c - b, d - c) + Vector3.Angle(d - c, e - d);

        // Whether a finger curled by `curl` is held out, by the least and the most curl seen of it and whether it was out.
        internal static bool IndexOutBy(float curl, float least, float most, bool wasOut)
        {
            if (most - least < CurlSpan) return false;
            return curl < least + (most - least) * (wasOut ? InShare : OutShare);
        }

        // For VrInput: whether the body tracking tells of this hand's index finger (0 left, 1 right) just now, with
        // enough seen of it to tell out from lying, and whether it is held out.
        public static bool TryIndexOut(int hand, out bool isOut)
        {
            isOut = false;
            if (!Wanted || !known || Time.frameCount - IndexFrame[hand] > 30 || CurlMost[hand] - CurlLeast[hand] < CurlSpan) return false;
            isOut = IndexIsOut[hand];
            return true;
        }

        // For the hands' log.
        public static string IndexText(int hand)
        {
            if (!Wanted) return "body tracking off";
            if (Time.frameCount - IndexFrame[hand] > 30) return "no finger joints from the body tracking";
            var span = CurlMost[hand] - CurlLeast[hand];
            return $"body tracking: finger curled {IndexCurl[hand]:0} degrees (seen {CurlLeast[hand]:0} to {CurlMost[hand]:0}{(span < CurlSpan ? ", too little to tell out from lying, the sensor decides" : $", out below {CurlLeast[hand] + span * OutShare:0}, in above {CurlLeast[hand] + span * InShare:0}")})";
        }

        // A direction, flat: degrees around up. False when it points up or down.
        private static bool Heading(Vector3 forward, out float angle)
        {
            angle = 0f;
            var flat = new Vector3(forward.x, 0f, forward.z);
            if (flat.sqrMagnitude < 1e-4f) return false;
            flat.Normalize();
            angle = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            return true;
        }
    }
    // Asks the runtime for XR_FB_body_tracking and reads the body's joints. Added to the OpenXR settings before the
    // loader starts (VrXr), with the experiment on.
    internal class VrBodyTrackingFeature : OpenXRFeature
    {
        public const string Extension = "XR_FB_body_tracking";

        private const int TypeCreateInfo = 1000076001;
        private const int TypeLocateInfo = 1000076002;
        private const int TypeLocations = 1000076005;
        private const int Joints = 70;
        private const int JointSize = 40;

        [StructLayout(LayoutKind.Sequential)]
        private struct CreateInfo { public int type; public IntPtr next; public int bodyJointSet; }

        [StructLayout(LayoutKind.Sequential)]
        private struct LocateInfo { public int type; public IntPtr next; public ulong baseSpace; public long time; }

        [StructLayout(LayoutKind.Sequential)]
        private struct Locations
        {
            public int type; public IntPtr next; public uint isActive; public float confidence; public uint jointCount;
            public IntPtr jointLocations; public uint skeletonChangedCount; public long time;
        }

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int CreateFn(ulong session, ref CreateInfo info, out ulong tracker);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int LocateFn(ulong tracker, ref LocateInfo info, ref Locations locations);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int DestroyFn(ulong tracker);

        private static VrXr.GetInstanceProcAddrFn getProc;
        private static CreateFn create;
        private static LocateFn locate;
        private static DestroyFn destroy;
        private static ulong session, tracker, space;
        private static IntPtr buffer;
        private static bool offered;
        private static int failed;
        private static bool located;

        protected override IntPtr HookGetInstanceProcAddr(IntPtr func)
        {
            getProc = Marshal.GetDelegateForFunctionPointer<VrXr.GetInstanceProcAddrFn>(func);
            return func;
        }

        protected override bool OnInstanceCreate(ulong xrInstance)
        {
            offered = false;
            tracker = 0;
            failed = 0;
            try
            {
                if (OpenXRRuntime.IsExtensionEnabled(Extension))
                {
                    create = Get<CreateFn>(xrInstance, "xrCreateBodyTrackerFB");
                    locate = Get<LocateFn>(xrInstance, "xrLocateBodyJointsFB");
                    destroy = Get<DestroyFn>(xrInstance, "xrDestroyBodyTrackerFB");
                    offered = create != null && locate != null && destroy != null;
                }
                Plugin.Log.LogInfo(offered ? $"Body tracking: the runtime '{OpenXRRuntime.name}' has {Extension}"
                    : $"Body tracking: the runtime '{OpenXRRuntime.name}' does not offer {Extension}, the body's heading stays a guess");
            }
            catch (Exception e)
            {
                offered = false;
                Plugin.Log.LogWarning($"Body tracking: off, {e.Message}");
            }
            return true;
        }

        private static T Get<T>(ulong instance, string name) where T : Delegate
        {
            if (getProc == null) return null;
            var text = Marshal.StringToHGlobalAnsi(name);
            var into = Marshal.AllocHGlobal(IntPtr.Size);
            try
            {
                Marshal.WriteIntPtr(into, IntPtr.Zero);
                if (getProc(instance, text, into) != 0) return null;
                var function = Marshal.ReadIntPtr(into);
                return function == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(function);
            }
            finally
            {
                Marshal.FreeHGlobal(text);
                Marshal.FreeHGlobal(into);
            }
        }

        protected override void OnSessionCreate(ulong xrSession)
        {
            session = xrSession;
            tracker = 0;
        }

        protected override void OnAppSpaceChange(ulong xrSpace) => space = xrSpace;

        protected override void OnSessionDestroy(ulong xrSession)
        {
            if (tracker != 0 && destroy != null)
            {
                try { destroy(tracker); }
                catch (Exception e) { Plugin.Log.LogWarning($"Body tracking: the tracker did not go ({e.Message})"); }
            }
            tracker = 0;
            session = 0;
            space = 0;
        }

        protected override void OnInstanceDestroy(ulong xrInstance)
        {
            offered = false;
            create = null;
            locate = null;
            destroy = null;
        }

        // The first joints (root, hips, spine, chest, neck, head, shoulders, arms, the wrists' twist) at the last frame's time, in the tracking
        // space, in Unity's axes: each joint's forward (its +Y) and its place. False without data.
        public static bool Locate(Vector3[] forward, Vector3[] place, bool[] valid, out float confidence)
        {
            confidence = 0f;
            var time = VrXr.FrameTime;
            if (!offered || session == 0 || time == 0 || failed > 5) return false;
            try
            {
                if (space == 0) space = GetCurrentAppSpace();
                if (space == 0) return false;
                if (tracker == 0)
                {
                    var info = new CreateInfo { type = TypeCreateInfo, bodyJointSet = 0 };
                    var made = create(session, ref info, out tracker);
                    if (made < 0 || tracker == 0)
                    {
                        tracker = 0;
                        failed++;
                        Plugin.Log.LogWarning($"Body tracking: no tracker from the runtime (result {made}){(failed > 5 ? ", given up" : "")}");
                        return false;
                    }
                    Plugin.Log.LogInfo("Body tracking: tracker made");
                }
                if (buffer == IntPtr.Zero) buffer = Marshal.AllocHGlobal(Joints * JointSize);
                var where = new LocateInfo { type = TypeLocateInfo, baseSpace = space, time = time };
                var found = new Locations { type = TypeLocations, jointCount = Joints, jointLocations = buffer };
                var result = locate(tracker, ref where, ref found);
                if (result < 0 || found.isActive == 0)
                {
                    if (located)
                    {
                        located = false;
                        Plugin.Log.LogInfo($"Body tracking: no body just now (result {result}, active {found.isActive})");
                    }
                    return false;
                }
                if (!located)
                {
                    located = true;
                    Plugin.Log.LogInfo($"Body tracking: the body is tracked, confidence {found.confidence:0.00}");
                }
                confidence = found.confidence;
                var floats = new float[7];
                for (var i = 0; i < forward.Length; i++)
                {
                    var at = buffer + i * JointSize;
                    var flags = (ulong)Marshal.ReadInt64(at);
                    valid[i] = (flags & 3UL) == 3UL;
                    if (!valid[i]) continue;
                    Marshal.Copy(at + 8, floats, 0, 7);
                    // OpenXR's axes (right, up, back) to Unity's (right, up, forward).
                    var ahead = new Quaternion(floats[0], floats[1], floats[2], floats[3]) * Vector3.up;
                    forward[i] = new Vector3(ahead.x, ahead.y, -ahead.z);
                    place[i] = new Vector3(floats[4], floats[5], -floats[6]);
                }
                return true;
            }
            catch (Exception e)
            {
                failed = 100;
                Plugin.Log.LogWarning($"Body tracking: off, {e.Message}");
                return false;
            }
        }
    }
}
