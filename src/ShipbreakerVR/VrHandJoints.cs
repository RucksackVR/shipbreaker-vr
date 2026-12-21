using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace ShipbreakerVR
{
    // Experimental, with the body tracking's switch (asked of the runtime only then): the hands' joints from the
    // runtime (XR_EXT_hand_tracking), for the index finger held out. Raik, 2026-12-13: the headset's own menu shows his
    // index finger as it is, lifted or lying on the trigger, but the game does not get it. What the game had was the
    // trigger's touch sensor, which over Virtual Desktop tells of a lying finger only now and then (his left one not
    // at all in a whole session), and the body tracking's joints, which do not go into the hands there ("no finger
    // joints", his log of that day). Virtual Desktop's runtime offers XR_EXT_hand_tracking and
    // XR_EXT_hand_tracking_data_source; with the latter a hand tracker may be fed from the controller (the pose the
    // headset makes up from the controller's sensors) as well as from the cameras. Whether it gives joints with a
    // controller in the hand is not known before the first run: the log tells ("Hand joints: ...").
    // One tracker per hand, its joints read once a frame at the last frame's display time. How far the index finger is
    // curled, and what counts as held out, as with the body's joints (VrBodyTracking.Curl, IndexOutBy).
    internal static class VrHandJoints
    {
        // The index finger's joints in a hand's 26: metacarpal, proximal, intermediate, distal, tip.
        private const int Index = 6;
        private const int Joints = 26;

        private static readonly Vector3[] Place = new Vector3[Joints];
        private static readonly bool[] Valid = new bool[Joints];
        private static readonly float[] Curl = new float[2];
        private static readonly float[] Least = { 999f, 999f };
        private static readonly float[] Most = { -1f, -1f };
        private static readonly bool[] IsOut = new bool[2];
        private static readonly int[] Frame = { -100, -100 };
        private static readonly bool[] Active = new bool[2];
        private static readonly int[] Source = new int[2];
        private static float logAt;
        private static int logs;

        // From VrFrame, each frame.
        public static void Update()
        {
            if (!VrXr.IsRunning || !VrBodyTracking.Wanted) return;
            for (var hand = 0; hand < 2; hand++)
            {
                Active[hand] = VrHandJointsFeature.Locate(hand, Place, Valid, out Source[hand]);
                if (!Active[hand]) continue;
                var all = true;
                for (var j = 0; j < 5; j++) all &= Valid[Index + j];
                if (!all) continue;
                var curl = VrBodyTracking.Curl(Place[Index], Place[Index + 1], Place[Index + 2], Place[Index + 3], Place[Index + 4]);
                Curl[hand] = Frame[hand] < 0 ? curl : Mathf.Lerp(Curl[hand], curl, 0.5f);
                Frame[hand] = Time.frameCount;
                Least[hand] = Mathf.Min(Least[hand], Curl[hand]);
                var trigger = hand == 0 ? VrInput.Left.TriggerValue : VrInput.Right.TriggerValue;
                if (trigger < 0.05f) Most[hand] = Mathf.Max(Most[hand], Curl[hand]);
                IsOut[hand] = VrBodyTracking.IndexOutBy(Curl[hand], Least[hand], Most[hand], IsOut[hand]);
            }
            if (logs < 60 && Time.unscaledTime >= logAt && VrHandJointsFeature.Offered)
            {
                logs++;
                logAt = Time.unscaledTime + (logs < 6 ? 5f : 20f);
                Plugin.Log.LogInfo($"Hand joints: left {Text(0)}; right {Text(1)}");
            }
        }

        private static string Text(int hand)
        {
            if (!Active[hand]) return "none from the runtime just now";
            var source = Source[hand] == 2 ? "from the controller (made up from the trigger, does not count)" : Source[hand] == 1 ? "from the cameras" : "source not told (does not count)";
            if (Time.frameCount - Frame[hand] > 30) return $"active ({source}), but the index finger's joints are not valid";
            var span = Most[hand] - Least[hand];
            return $"{source}, index finger curled {Curl[hand]:0} degrees (seen {Least[hand]:0} to {Most[hand]:0}{(VrBodyTracking.IndexOutBy(Least[hand], Least[hand], Most[hand], false) ? $", out below {Least[hand] + span * 0.3f:0}, in above {Least[hand] + span * 0.5f:0}" : ", too little to tell out from lying")})";
        }

        // Only joints the cameras see count. Raik's run of 2026-12-13 over Virtual Desktop: with a controller in the
        // hand the joints come "from the controller", and the index finger in them is nothing but the trigger's pull
        // (13 degrees with the trigger let go, whether the finger lay on it or not, 76 at half a pull): the finger was
        // out whenever the trigger was not pulled.
        internal static bool Counts(int source) => source == 1;

        // For VrInput: whether the runtime tells of this hand's index finger (0 left, 1 right) just now, seen by the
        // cameras, with enough seen of it to tell out from lying, and whether it is held out.
        public static bool TryIndexOut(int hand, out bool isOut)
        {
            isOut = false;
            if (!Counts(Source[hand])) return false;
            if (!VrBodyTracking.Wanted || Time.frameCount - Frame[hand] > 30 || !VrBodyTracking.IndexOutBy(Least[hand], Least[hand], Most[hand], false)) return false;
            isOut = IsOut[hand];
            return true;
        }

        // For the hands' log.
        public static string IndexText(int hand) => !VrHandJointsFeature.Offered ? "no hand joints offered" : "hand joints: " + Text(hand);
    }

    // Asks the runtime for XR_EXT_hand_tracking (and its data source extension) and reads a hand's joints. Added to the
    // OpenXR settings before the loader starts (VrXr), with the body tracking's experiment on.
    internal class VrHandJointsFeature : OpenXRFeature
    {
        public const string Extension = "XR_EXT_hand_tracking";
        public const string SourceExtension = "XR_EXT_hand_tracking_data_source";
        public const string Extensions = Extension + " " + SourceExtension;

        private const int TypeCreateInfo = 1000051001;
        private const int TypeLocateInfo = 1000051002;
        private const int TypeLocations = 1000051003;
        private const int TypeSourceInfo = 1000428000;
        private const int TypeSourceState = 1000428001;
        private const int Joints = 26;
        private const int JointSize = 40;

        [StructLayout(LayoutKind.Sequential)]
        private struct CreateInfo { public int type; public IntPtr next; public int hand; public int handJointSet; }

        [StructLayout(LayoutKind.Sequential)]
        private struct SourceInfo { public int type; public IntPtr next; public uint count; public IntPtr sources; }

        [StructLayout(LayoutKind.Sequential)]
        private struct SourceState { public int type; public IntPtr next; public uint isActive; public int dataSource; }

        [StructLayout(LayoutKind.Sequential)]
        private struct LocateInfo { public int type; public IntPtr next; public ulong baseSpace; public long time; }

        [StructLayout(LayoutKind.Sequential)]
        private struct Locations { public int type; public IntPtr next; public uint isActive; public uint jointCount; public IntPtr jointLocations; }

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
        private static ulong session, space;
        private static readonly ulong[] Trackers = new ulong[2];
        private static readonly bool[] Located = new bool[2];
        private static IntPtr buffer, state;
        private static bool sources;
        private static int failed;

        public static bool Offered { get; private set; }

        protected override IntPtr HookGetInstanceProcAddr(IntPtr func)
        {
            getProc = Marshal.GetDelegateForFunctionPointer<VrXr.GetInstanceProcAddrFn>(func);
            return func;
        }

        protected override bool OnInstanceCreate(ulong xrInstance)
        {
            Offered = false;
            Trackers[0] = Trackers[1] = 0;
            failed = 0;
            try
            {
                if (OpenXRRuntime.IsExtensionEnabled(Extension))
                {
                    create = Get<CreateFn>(xrInstance, "xrCreateHandTrackerEXT");
                    locate = Get<LocateFn>(xrInstance, "xrLocateHandJointsEXT");
                    destroy = Get<DestroyFn>(xrInstance, "xrDestroyHandTrackerEXT");
                    Offered = create != null && locate != null && destroy != null;
                }
                sources = Offered && OpenXRRuntime.IsExtensionEnabled(SourceExtension);
                Plugin.Log.LogInfo(Offered
                    ? $"Hand joints: the runtime '{OpenXRRuntime.name}' has {Extension}{(sources ? $" and {SourceExtension}: asked for the hands from the cameras and from the controllers" : $", without {SourceExtension}")}"
                    : $"Hand joints: the runtime '{OpenXRRuntime.name}' does not offer {Extension}");
            }
            catch (Exception e)
            {
                Offered = false;
                Plugin.Log.LogWarning($"Hand joints: off, {e.Message}");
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
            Trackers[0] = Trackers[1] = 0;
        }

        protected override void OnAppSpaceChange(ulong xrSpace) => space = xrSpace;

        protected override void OnSessionDestroy(ulong xrSession)
        {
            for (var hand = 0; hand < 2; hand++)
            {
                if (Trackers[hand] != 0 && destroy != null)
                {
                    try { destroy(Trackers[hand]); }
                    catch (Exception e) { Plugin.Log.LogWarning($"Hand joints: a tracker did not go ({e.Message})"); }
                }
                Trackers[hand] = 0;
            }
            session = 0;
            space = 0;
        }

        protected override void OnInstanceDestroy(ulong xrInstance)
        {
            Offered = false;
            create = null;
            locate = null;
            destroy = null;
        }

        // A hand's joints (0 left, 1 right) at the last frame's time, in the tracking space, in Unity's axes. False
        // without data. `source`: 1 the cameras, 2 the controller, 0 not told.
        public static bool Locate(int hand, Vector3[] place, bool[] valid, out int source)
        {
            source = 0;
            var time = VrXr.FrameTime;
            if (!Offered || session == 0 || time == 0 || failed > 5) return false;
            try
            {
                if (space == 0) space = GetCurrentAppSpace();
                if (space == 0) return false;
                if (Trackers[hand] == 0)
                {
                    var info = new CreateInfo { type = TypeCreateInfo, hand = hand + 1, handJointSet = 0 };
                    var asked = IntPtr.Zero;
                    var list = IntPtr.Zero;
                    try
                    {
                        if (sources)
                        {
                            // From the cameras (1) and from the controller (2).
                            list = Marshal.AllocHGlobal(8);
                            Marshal.WriteInt32(list, 0, 1);
                            Marshal.WriteInt32(list, 4, 2);
                            asked = Marshal.AllocHGlobal(Marshal.SizeOf<SourceInfo>());
                            Marshal.StructureToPtr(new SourceInfo { type = TypeSourceInfo, count = 2, sources = list }, asked, false);
                            info.next = asked;
                        }
                        var made = create(session, ref info, out Trackers[hand]);
                        if (made < 0 || Trackers[hand] == 0)
                        {
                            Trackers[hand] = 0;
                            failed++;
                            Plugin.Log.LogWarning($"Hand joints: no tracker for the {(hand == 0 ? "left" : "right")} hand from the runtime (result {made}){(failed > 5 ? ", given up" : "")}");
                            return false;
                        }
                        Plugin.Log.LogInfo($"Hand joints: tracker made for the {(hand == 0 ? "left" : "right")} hand");
                    }
                    finally
                    {
                        if (asked != IntPtr.Zero) Marshal.FreeHGlobal(asked);
                        if (list != IntPtr.Zero) Marshal.FreeHGlobal(list);
                    }
                }
                if (buffer == IntPtr.Zero) buffer = Marshal.AllocHGlobal(Joints * JointSize);
                if (state == IntPtr.Zero) state = Marshal.AllocHGlobal(Marshal.SizeOf<SourceState>());
                var where = new LocateInfo { type = TypeLocateInfo, baseSpace = space, time = time };
                var found = new Locations { type = TypeLocations, jointCount = Joints, jointLocations = buffer };
                if (sources)
                {
                    Marshal.StructureToPtr(new SourceState { type = TypeSourceState }, state, false);
                    found.next = state;
                }
                var result = locate(Trackers[hand], ref where, ref found);
                var active = result >= 0 && found.isActive != 0;
                if (active != Located[hand])
                {
                    Located[hand] = active;
                    Plugin.Log.LogInfo(active ? $"Hand joints: the {(hand == 0 ? "left" : "right")} hand's joints come"
                        : $"Hand joints: none for the {(hand == 0 ? "left" : "right")} hand just now (result {result}, active {found.isActive})");
                }
                if (!active) return false;
                if (sources)
                {
                    var told = Marshal.PtrToStructure<SourceState>(state);
                    if (told.isActive != 0) source = told.dataSource;
                }
                var floats = new float[7];
                for (var i = 0; i < place.Length && i < Joints; i++)
                {
                    var at = buffer + i * JointSize;
                    var flags = (ulong)Marshal.ReadInt64(at);
                    valid[i] = (flags & 2UL) == 2UL;
                    if (!valid[i]) continue;
                    Marshal.Copy(at + 8, floats, 0, 7);
                    // OpenXR's axes (right, up, back) to Unity's (right, up, forward).
                    place[i] = new Vector3(floats[4], floats[5], -floats[6]);
                }
                return true;
            }
            catch (Exception e)
            {
                failed = 100;
                Plugin.Log.LogWarning($"Hand joints: off, {e.Message}");
                return false;
            }
        }
    }
}
