using UnityEngine;
using UnityEngine.XR;

namespace ShipbreakerVR
{
    // The two motion controllers, read in one place. Once per frame (VrFrame, before the physics and the game's updates)
    // the buttons, triggers, grips and sticks are taken as a snapshot, with one hysteresis for the trigger and the grip
    // and press and release edges, so every module sees the same state for the whole frame: before, a grip resting
    // between 0.4 and 0.5 counted as let go for drawing tools and as held for climbing and the hands.
    // Poses are not part of the snapshot: the runtime updates them once more right before rendering, and the tool
    // models, the arms and the laser follow that latest pose. They are read live through the same devices
    // (TryGetGripPose, TryGetAimPose).
    internal static class VrInput
    {
        // Trigger and grip: pressed from PressAt, let go below ReleaseAt.
        public const float PressAt = 0.5f;
        public const float ReleaseAt = 0.4f;

        // The aim pose points where the controller points; the device (grip) pose runs along the handle, tilted upward.
        public static readonly InputFeatureUsage<Vector3> PointerPosition = new InputFeatureUsage<Vector3>("PointerPosition");
        public static readonly InputFeatureUsage<Quaternion> PointerRotation = new InputFeatureUsage<Quaternion>("PointerRotation");
        // The trigger's touch sensor ('Oculus Touch Controller OpenXR' has it, also over Virtual Desktop; not every
        // controller or runtime does).
        public static readonly InputFeatureUsage<bool> TriggerTouch = new InputFeatureUsage<bool>("TriggerTouch");
        // The thumb rest's touch sensor, where a controller and the plugin have it (the buttons' and the stick's are
        // CommonUsages).
        public static readonly InputFeatureUsage<bool> ThumbrestTouch = new InputFeatureUsage<bool>("ThumbrestTouch");
        // The grip's force sensor of the Valve Index (VrIndexProfile); its GripValue is the fingers' wrap round the handle.
        public static readonly InputFeatureUsage<float> GripForceUsage = new InputFeatureUsage<float>("GripForce");
        // With a force sensor the grip lets go below this force (or with the fingers opening, see IndexHolds).
        private const float ForceLetGo = 0.05f;

        // Whether a hand holds by its grip's force (Index controllers through our profile), not by its value.
        public static bool ForceGrip => Left.ForceSensed || Right.ForceSensed;

        // The Index's grip, as SteamVR's grab mode reads it (xrizer's account of it): one scale, the wrap from 0 to 1 and
        // above that 1 plus the force, so a hand only resting on the handle (a high wrap, no force) never holds. It takes
        // hold at the force set (VrSettings.IndexGripForce) and lets go below ForceLetGo, or once the fingers open.
        internal static bool IndexHolds(float wrap, float force, bool held, float holdAt)
        {
            var scale = force > 0f ? 1f + force : wrap;
            return scale >= (held ? 1f + Mathf.Min(ForceLetGo, holdAt * 0.5f) : 1f + holdAt);
        }

        // Whether that hand's force sensor counts. From the start, so that before the first squeeze a hand lying on the
        // handle does not hold either (Raik, 2026-12-28). Only where the sensor plainly tells nothing, the grip holds by
        // the wrap as on other controllers: GripTries times the open fingers closed all the way within GripTryTime
        // seconds, as one does who tries to hold and cannot, without any force ever. The first force told ends that.
        internal sealed class ForceSensor
        {
            private const float Open = 0.3f, Closed = 0.9f;
            private const int GripTries = 5;
            private const float GripTryTime = 10f;
            private readonly float[] tries = new float[GripTries];
            private int count;
            private bool opened;
            public bool Told { get; private set; }
            public bool Silent { get; private set; }

            public bool Counts(float wrap, float force, float now)
            {
                if (force > 0f)
                {
                    Told = true;
                    Silent = false;
                }
                if (Told) return true;
                if (wrap <= Open) opened = true;
                else if (opened && wrap >= Closed)
                {
                    opened = false;
                    tries[count++ % GripTries] = now;
                    // The oldest of the last GripTries - 1 before this one.
                    if (count >= GripTries && now - tries[count % GripTries] <= GripTryTime) Silent = true;
                }
                return !Silent;
            }
        }
        // A stick moved this far has a thumb on it, whatever its sensor tells.
        private const float ThumbOnStick = 0.2f;
        // A trigger pulled this far has a finger on it, whatever its sensor tells; and a finger is off only after this
        // long without a touch, in seconds: the sensors flicker.
        private const float FingerOnTrigger = 0.05f;
        // 0.8 s since Raik's word of 2026-12-05: "lying on is the default, held out is what takes a little effort". The
        // sensor only tells touch or none, not how far off the finger is, so the effort is in the time it is held off.
        // 0.4 s since 2026-12-11 (Raik: thumbs up works very well by now, "the hand gestures can react a good deal
        // quicker"); the gaps his trigger sensor left with the finger lying on it were 0.24 s.
        private const float FingerOffAfter = 0.4f;
        // The thumb counts as off sooner (Raik, 2026-12-06: 0.4 s to try, then he decides for good; 0.25 s since
        // 2026-12-11, quicker as the index finger).
        private const float ThumbOffAfter = 0.25f;
        // The trigger's sensor tells of a finger lying on it only in short pulses on some controllers (Raik's log of
        // 2026-12-12 over Virtual Desktop: 72 changes in a session, touches lost after a fraction of a second with the
        // finger still on; "the index fingers come out quite reliably, but rarely curl in again without pulling the
        // trigger"): the finger came in at a pulse and was out again 0.4 s later. So after a touch shorter than
        // SolidTouch the finger counts as off only after FlickerOffAfter; after a touch held that long, a lift is a
        // lift and counts after FingerOffAfter as before.
        private const float SolidTouch = 0.3f;
        private const float FlickerOffAfter = 1.5f;

        // After how long without a touch the index finger counts as off the trigger, by how long its last touch was told.
        internal static float OffAfter(float touchLength) => touchLength >= SolidTouch ? FingerOffAfter : FlickerOffAfter;
        // The grip's button closes the empty hand (VrHands.Curl) from SqueezeFrom of its travel (a finger resting on it)
        // to SqueezeFull.
        private const float SqueezeFrom = 0.03f;
        private const float SqueezeFull = 0.9f;

        // How far the grip's button closes the empty hand (0 to 1).
        internal static float Squeezed(float grip) => Mathf.InverseLerp(SqueezeFrom, SqueezeFull, grip);

        // The wrist relative to the grip pose (which runs along the handle): an estimate, about 8 cm behind the grip.
        public static readonly Vector3 WristBehindGrip = new Vector3(0f, 0f, -0.08f);

        public struct Button
        {
            public bool Down;
            // Went down or up since the previous frame.
            public bool Pressed;
            public bool Released;

            public void Set(bool down)
            {
                Pressed = down && !Down;
                Released = !down && Down;
                Down = down;
            }
        }

        public class Hand
        {
            public readonly XRNode Node;
            public readonly string Name;
            public InputDevice Device;
            // The controller is connected; and tracked, with a position.
            public bool Valid;
            public bool Tracked;
            public float TriggerValue;
            // The index finger is off the trigger: its touch sensor has told of touches before and tells of none for
            // FingerOffAfter now, nor is the trigger pulled. Without such a sensor never (VrHands: pointing).
            public bool IndexSensed;
            private float indexTouchedAt = -10f;
            private bool indexDead;
            // What the trigger's sensor itself told last, and the smallest pull it told of a touch with so far (1 = never):
            // a runtime that makes the touch up from the pull never tells of one at no pull at all (VrHands' log).
            public bool IndexTouchRaw;
            // How often the sensor's telling changed, and the shortest and longest time it told of no touch between two
            // touches so far, in seconds (VrHands' log): a finger lying on the trigger that the sensor loses now and then
            // shows as many short gaps.
            public int TouchChanges;
            public float ShortestGap = 99f;
            public float LongestGap;
            private float goneSince = -1f;
            public float TouchAtLeastPull = 1f;
            private float untouchedSince = -1f;
            // With body tracking that tells of the finger itself (VrBodyTracking.TryIndexOut): by how far it is curled.
            // The same from the runtime's hand joints (VrHandJoints), which come first. Without either, by the trigger's
            // sensor, and then only after the sensor itself told of the finger leaving since the trigger was last
            // pulled: a sensor that tells nothing (Raik's left one, a whole session of 2026-12-13) had the finger out
            // again 0.4 s after every pull. Not while it is pulled: his sensors told of no touch at every pull of 0.2
            // and more that the log has (9 of 9), so "none" during a pull is no finger leaving.
            public bool IndexOff
            {
                get
                {
                    if (!Valid) return false;
                    var hand = Node == XRNode.LeftHand ? 0 : 1;
                    if (VrHandJoints.TryIndexOut(hand, out var isOut) || VrBodyTracking.TryIndexOut(hand, out isOut))
                        return isOut && TriggerValue <= FingerOnTrigger;
                    return IndexSensed && leftAt > pulledAt && Time.unscaledTime - indexTouchedAt > IndexOffAfter;
                }
            }
            // When the sensor last told of the finger leaving the trigger, and when the trigger was last pulled.
            private float leftAt = -10f;
            private float changedAt = -100f;
            private float pulledAt = -20f;
            // How long the sensor's last touch was told, and after how long without one the finger counts as off (OffAfter).
            public float LastTouchLength;
            public float IndexOffAfter = FingerOffAfter;
            private float touchSince = -1f;
            // The thumb is off the controller, as the index finger is off the trigger (VrHands: thumbs up; Raik,
            // 2026-12-06): the touch sensors of the two buttons, the stick and the thumb rest, as many as the controller
            // has, tell of no touch for FingerOffAfter, and no button is pressed nor the stick moved. Without any such
            // sensor never; and sensors that tell of no touch while a button is held for a second do not count.
            public bool ThumbSensed;
            public bool ThumbTouchRaw;
            private float thumbTouchedAt = -10f;
            private float thumbUnsensedSince = -1f;
            private bool thumbDead;
            public bool ThumbOff => Valid && ThumbSensed && Time.unscaledTime - thumbTouchedAt > ThumbOffAfter;
            public float GripValue;
            // The grip's force (Index), and whether this hand has told of one: a sensor that never gives more than 0 is
            // not trusted, the grip holds by its value then as on every other controller.
            public float GripForce;
            public bool ForceSensed;
            private readonly ForceSensor forceSensor = new ForceSensor();
            private bool forceTold, forceSilent;
            public Vector2 Stick;
            public Button Trigger;
            public Button Grip;
            // A / X and B / Y.
            public Button Primary;
            public Button Secondary;
            public Button StickClick;
            // While fitting (VrAdjust): the trigger as the panel's laser sees it; Trigger itself stays released then, so no
            // tool fires.
            public bool AdjustTriggerPressed;
            private Button adjustTrigger;

            public Hand(XRNode node, string name)
            {
                Node = node;
                Name = name;
            }

            public bool IsLeft => Node == XRNode.LeftHand;

            public Hand Other => IsLeft ? Right : Left;

            // The device, looked up again while it is missing (switched off, not yet connected).
            public bool Get()
            {
                if (!Device.isValid)
                {
                    Device = InputDevices.GetDeviceAtXRNode(Node);
                    // Which profile the hand came through (VrControllerProfiles), once for each new one.
                    if (Device.isValid && Device.name != loggedDevice)
                    {
                        loggedDevice = Device.name;
                        VrControllerProfiles.LogDevice(Name, Device);
                    }
                }
                return Device.isValid;
            }

            private string loggedDevice;

            // The grip pose's position in tracking space, read now.
            public bool TryGetPosition(out Vector3 position)
            {
                position = Vector3.zero;
                if (!Get() || !Device.TryGetFeatureValue(CommonUsages.devicePosition, out position)) return false;
                Steady(ref position);
                var none = Quaternion.identity;
                Fit(ref position, ref none);
                return true;
            }

            // The grip pose of the hand in tracking space, read now: the controller's, moved as fitted (VrHandFit).
            public bool TryGetGripPose(out Vector3 position, out Quaternion rotation)
            {
                if (!TryGetControllerPose(out position, out rotation)) return false;
                Fit(ref position, ref rotation);
                return true;
            }

            // The hand's place against the controller (VrHandFit) on a pose of the controller's.
            private void Fit(ref Vector3 position, ref Quaternion rotation)
            {
                if (TryGetControllerPose(out var grip, out var gripTurn) && VrHandFit.Offset(this, grip, gripTurn, out var at, out var turn))
                    VrHandFit.Carry(grip, gripTurn, at, turn, ref position, ref rotation);
            }

            // The controller's own grip pose in tracking space, wherever the hand sits against it.
            public bool TryGetControllerPose(out Vector3 position, out Quaternion rotation)
            {
                rotation = Quaternion.identity;
                position = Vector3.zero;
                if (!Get() || !Device.TryGetFeatureValue(CommonUsages.devicePosition, out position)
                    || !Device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation)) return false;
                Steady(ref position, ref rotation);
                return true;
            }

            // The aim pose (or the grip pose without one) of a tracked controller in tracking space, read now.
            public bool TryGetAimPose(out Vector3 position, out Quaternion rotation, out bool pointer)
            {
                if (!TryGetPointerPose(out position, out rotation, out pointer)) return false;
                Fit(ref position, ref rotation);
                rotation *= Tilt;
                return true;
            }

            // The same without the hands' own tilt (Steuerung/HandNeigung) and place (VrHandFit): for laser pointers on a menu, which go the way
            // the controller itself points, along its buttons' face, whatever tilt the hands and tools are set to.
            public bool TryGetPointerPose(out Vector3 position, out Quaternion rotation, out bool pointer)
            {
                position = Vector3.zero;
                rotation = Quaternion.identity;
                pointer = false;
                if (!Get()) return false;
                if (Device.TryGetFeatureValue(CommonUsages.isTracked, out var tracked) && !tracked) return false;
                pointer = Device.TryGetFeatureValue(PointerPosition, out position) && Device.TryGetFeatureValue(PointerRotation, out rotation);
                if (pointer) Steady(ref position, ref rotation);
                else if (!TryGetControllerPose(out position, out rotation)) return false;
                return true;
            }

            // The grip's position and where the controller points, in tracking space as the runtime gives them, without the
            // hand smoothing (Steady): for measuring throws, where its lag would bend the way (VrClimb.Track).
            public bool TryGetRawPose(out Vector3 position, out Quaternion rotation)
            {
                position = Vector3.zero;
                rotation = Quaternion.identity;
                if (!Get() || !Device.TryGetFeatureValue(CommonUsages.devicePosition, out position)) return false;
                if (!Device.TryGetFeatureValue(PointerRotation, out rotation) && !Device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation)) return false;
                Fit(ref position, ref rotation);
                return true;
            }

            // Where the controller points: the aim pose's rotation, or the grip pose's without one.
            public bool TryGetAimRotation(out Quaternion rotation)
            {
                rotation = Quaternion.identity;
                if (Get() && Device.TryGetFeatureValue(PointerRotation, out rotation))
                {
                    var unused = Vector3.zero;
                    Steady(ref unused, ref rotation, false);
                }
                else if (!TryGetControllerPose(out _, out rotation)) return false;
                var place = Vector3.zero;
                Fit(ref place, ref rotation);
                rotation *= Tilt;
                return true;
            }

            // A hand that holds a demo charge or the charges' detonator is steadied (Raik, 2026-11-18: "smooth the
            // movement very slightly, it trembles a little too much with the hand's natural unrest"): the controller's
            // pose is filtered, the tremor within SteadyWithin and SteadyAngle taken out and the rest followed with a
            // short lag (as VrToolSteady does for the turn of the cutter and the grapple). Worked out once a frame from
            // the grip pose; every pose read in that frame (grip, aim) is moved rigidly by the same step, so hand,
            // charge and aim stay together.
            private const float SteadyWithin = 0.004f;
            private const float SteadyAngle = 1.2f;
            private const float SteadyLag = 0.05f;
            // Raik (2026-11-23, for the trailer's videos: "the hands tremble in front of the face, that can hardly be
            // avoided; a slight, really slight smoothing"): every controller's pose is smoothed (comfort option
            // Anzeige/HandGlaettungStaerke, 0 to 100, 10 by default since 0.35.0, VrToolSteady.HandSmoothing): the
            // tremor is followed slowly, a real movement the faster the further the pose is behind (VrToolSteady.Follow).
            // The same filter and the same rigid step for every pose read as for the charges, whose stronger steadying
            // goes first.
            private int steadyFrame = -1;
            private bool steadied;
            private Vector3 steadyRaw, steadyAt;
            private Quaternion steadyTurn = Quaternion.identity, steadyBy = Quaternion.identity;

            private void Steady(ref Vector3 position)
            {
                var none = Quaternion.identity;
                Steady(ref position, ref none);
            }

            private void Steady(ref Vector3 position, ref Quaternion rotation, bool place = true)
            {
                if (steadyFrame != Time.frameCount)
                {
                    steadyFrame = Time.frameCount;
                    var at = Vector3.zero;
                    var turn = Quaternion.identity;
                    var charge = VrXr.IsRunning && VrChargeByHand.Steadies(this);
                    var smooth = VrXr.IsRunning && VrSettings.HandSmoothing != null ? VrSettings.HandSmoothing.Value : 0f;
                    VrToolSteady.HandSmoothing(smooth, out var within, out var angle, out var lag);
                    var wanted = (charge || within > 0f || angle > 0f)
                        && Device.TryGetFeatureValue(CommonUsages.devicePosition, out at) && Device.TryGetFeatureValue(CommonUsages.deviceRotation, out turn);
                    if (!wanted) steadied = false;
                    else
                    {
                        if (!steadied)
                        {
                            steadyAt = at;
                            steadyTurn = turn;
                        }
                        else if (charge)
                        {
                            var follow = 1f - Mathf.Exp(-Time.unscaledDeltaTime / SteadyLag);
                            steadyAt = Vector3.Lerp(steadyAt, at, VrToolSteady.Share((at - steadyAt).magnitude, SteadyWithin) * follow);
                            steadyTurn = Quaternion.Slerp(steadyTurn, turn, VrToolSteady.Share(Quaternion.Angle(steadyTurn, turn), SteadyAngle) * follow);
                        }
                        else
                        {
                            var dt = Time.unscaledDeltaTime;
                            steadyAt = Vector3.Lerp(steadyAt, at, VrToolSteady.Follow((at - steadyAt).magnitude, within, lag, dt));
                            steadyTurn = Quaternion.Slerp(steadyTurn, turn, VrToolSteady.Follow(VrToolSteady.Angle(steadyTurn, turn), angle, lag, dt));
                        }
                        steadied = true;
                        steadyRaw = at;
                        steadyBy = steadyTurn * Quaternion.Inverse(turn);
                    }
                }
                if (!steadied) return;
                if (place) position = steadyAt + steadyBy * (position - steadyRaw);
                rotation = steadyBy * rotation;
            }

            // Steuerung/HandNeigung: hands, tools and beams tipped forward (positive) or back against the controller.
            private static Quaternion Tilt => Quaternion.AngleAxis(VrSettings.HandTilt.Value, Vector3.right);

            public void Buzz(float amplitude, float seconds)
            {
                if (Device.isValid) Device.SendHapticImpulse(0, amplitude, seconds);
            }

            // Where the thumb is, from the touch sensors under it (see ThumbOff). used: a button under it is pressed;
            // moved: the stick is.
            private void ReadThumb(bool used, bool moved)
            {
                var has = false;
                var touched = false;
                if (Device.TryGetFeatureValue(CommonUsages.primaryTouch, out var on)) { has = true; touched |= on; }
                if (Device.TryGetFeatureValue(CommonUsages.secondaryTouch, out on)) { has = true; touched |= on; }
                if (Device.TryGetFeatureValue(CommonUsages.primary2DAxisTouch, out on)) { has = true; touched |= on; }
                if (Device.TryGetFeatureValue(ThumbrestTouch, out on)) { has = true; touched |= on; }
                ThumbTouchRaw = touched;
                if (touched)
                {
                    thumbUnsensedSince = -1f;
                    if (thumbDead)
                    {
                        thumbDead = false;
                        Plugin.Log?.LogInfo($"Input: the {Name} controller's thumb sensors tell of a touch after all, they count again");
                    }
                }
                else if (has && used)
                {
                    if (thumbUnsensedSince < 0f) thumbUnsensedSince = Time.unscaledTime;
                    else if (!thumbDead && Time.unscaledTime - thumbUnsensedSince > 1f)
                    {
                        thumbDead = true;
                        ThumbSensed = false;
                        Plugin.Log?.LogInfo($"Input: a button of the {Name} controller is held for a second without its sensors telling of a thumb: they do not count, no thumbs up with this hand until they do");
                    }
                }
                else thumbUnsensedSince = -1f;
                if (has && !ThumbSensed && !thumbDead)
                {
                    ThumbSensed = true;
                    var names = new System.Collections.Generic.List<InputFeatureUsage>();
                    Device.TryGetFeatureUsages(names);
                    var touch = string.Join(", ", names.FindAll(each => each.name.IndexOf("Touch", System.StringComparison.OrdinalIgnoreCase) >= 0).ConvertAll(each => each.name));
                    Plugin.Log?.LogInfo($"Input: the {Name} controller tells where the thumb is (its touch sensors: {touch})");
                }
                if (touched || used || moved) thumbTouchedAt = Time.unscaledTime;
            }

            public void Read()
            {
                Valid = VrXr.IsRunning && Get();
                Tracked = Valid && (!Device.TryGetFeatureValue(CommonUsages.isTracked, out var tracked) || tracked)
                    && Device.TryGetFeatureValue(CommonUsages.devicePosition, out _);
                TriggerValue = GripValue = GripForce = 0f;
                Stick = Vector2.zero;
                bool primary = false, secondary = false, stickClick = false;
                if (Valid)
                {
                    Device.TryGetFeatureValue(CommonUsages.trigger, out TriggerValue);
                    // The trigger's touch sensor: the index finger lying on it. It counts only once it has told of a
                    // touch: a controller or runtime without it would show the finger off for good.
                    var has = Device.TryGetFeatureValue(TriggerTouch, out var onTrigger);
                    var touched = has && onTrigger;
                    if (touched != IndexTouchRaw)
                    {
                        // For the log, the first of them: at which pull the sensor's telling changes, and after how long.
                        if (TouchChanges < 40)
                            Plugin.Log?.LogInfo($"Input: the {Name} trigger's sensor tells {(touched ? "of a touch" : "of none")} at a pull of {TriggerValue:0.00}, {Mathf.Min(Time.unscaledTime - changedAt, 99f):0.00} s after its last change");
                        changedAt = Time.unscaledTime;
                        TouchChanges++;
                        if (!touched) leftAt = Time.unscaledTime;
                        if (touched) touchSince = Time.unscaledTime;
                        else if (touchSince >= 0f)
                        {
                            LastTouchLength = Time.unscaledTime - touchSince;
                            IndexOffAfter = OffAfter(LastTouchLength);
                        }
                        if (!touched) goneSince = Time.unscaledTime;
                        else if (goneSince >= 0f)
                        {
                            var gap = Time.unscaledTime - goneSince;
                            if (gap < ShortestGap) ShortestGap = gap;
                            if (gap > LongestGap) LongestGap = gap;
                        }
                    }
                    IndexTouchRaw = touched;
                    if (touched && TriggerValue < TouchAtLeastPull) TouchAtLeastPull = TriggerValue;
                    // The sensor counts as soon as the controller has it, not only after its first touch (Raik's log,
                    // 2026-12-05: the left hand, its finger held off from the start, did not point until the trigger
                    // had been touched once). A sensor that is named but never tells of a touch shows itself when the
                    // trigger is pulled without one: then it does not count, for good.
                    // Only held pulled for a second without any touch told: pulled quickly, the pull comes a moment
                    // before the touch does (Raik's left hand, thrusting, was counted out at once and for good). And
                    // a touch told later brings the sensor back.
                    if (touched)
                    {
                        untouchedSince = -1f;
                        if (indexDead)
                        {
                            indexDead = false;
                            Plugin.Log?.LogInfo($"Input: the {Name} controller's trigger sensor tells of a touch after all, it counts again");
                        }
                    }
                    else if (has && TriggerValue > 0.5f)
                    {
                        if (untouchedSince < 0f) untouchedSince = Time.unscaledTime;
                        else if (!indexDead && Time.unscaledTime - untouchedSince > 1f)
                        {
                            indexDead = true;
                            IndexSensed = false;
                            Plugin.Log?.LogInfo($"Input: the {Name} controller's trigger is held pulled for a second without its sensor telling of a touch: the sensor does not count, no pointing with this hand until it does");
                        }
                    }
                    else untouchedSince = -1f;
                    if (has && !IndexSensed && !indexDead)
                    {
                        IndexSensed = true;
                        Plugin.Log?.LogInfo($"Input: the {Name} controller's trigger tells where the index finger is");
                    }
                    if (touched || TriggerValue > FingerOnTrigger) indexTouchedAt = Time.unscaledTime;
                    if (TriggerValue > FingerOnTrigger) pulledAt = Time.unscaledTime;
                    Device.TryGetFeatureValue(CommonUsages.grip, out GripValue);
                    // Only our Index profile has the usage; every other controller holds by the grip's value.
                    ForceSensed = Device.TryGetFeatureValue(GripForceUsage, out GripForce) && forceSensor.Counts(GripValue, GripForce, Time.unscaledTime);
                    if (forceSensor.Told != forceTold || forceSensor.Silent != forceSilent)
                    {
                        forceTold = forceSensor.Told;
                        forceSilent = forceSensor.Silent;
                        Plugin.Log?.LogInfo(forceSilent
                            ? $"Input: the {Name} controller's grip was closed several times without telling any force: its sensor does not count, it holds by the fingers' wrap until it does"
                            : $"Input: the {Name} controller's grip tells its force (Index): it holds by a squeeze of {VrSettings.IndexGripForce?.Value ?? 0.25f:0.00}, not by the fingers lying on it");
                    }
                    Device.TryGetFeatureValue(CommonUsages.primary2DAxis, out Stick);
                    Device.TryGetFeatureValue(CommonUsages.primaryButton, out primary);
                    Device.TryGetFeatureValue(CommonUsages.secondaryButton, out secondary);
                    Device.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out stickClick);
                    ReadThumb(primary || secondary || stickClick, Stick.magnitude > ThumbOnStick);
                }
                Trigger.Set(TriggerValue >= (Trigger.Down ? ReleaseAt : PressAt));
                Grip.Set(ForceSensed ? IndexHolds(GripValue, GripForce, Grip.Down, VrSettings.IndexGripForce?.Value ?? 0.25f)
                    : GripValue >= (Grip.Down ? ReleaseAt : PressAt));
                Primary.Set(primary);
                Secondary.Set(secondary);
                StickClick.Set(stickClick);
                adjustTrigger.Set(TriggerValue >= (adjustTrigger.Down ? ReleaseAt : PressAt));
                AdjustTriggerPressed = adjustTrigger.Pressed;
                if (VrAdjust.On)
                {
                    Trigger = default;
                    TriggerValue = 0f;
                }
            }
        }

        public static readonly Hand Left = new Hand(XRNode.LeftHand, "left");
        public static readonly Hand Right = new Hand(XRNode.RightHand, "right");

        public static Hand Of(XRNode node) => node == XRNode.LeftHand ? Left : Right;

        // From VrFrame, once per frame. Without VR nothing is pressed.
        public static void Update()
        {
            Left.Read();
            Right.Read();
        }
    }
}
