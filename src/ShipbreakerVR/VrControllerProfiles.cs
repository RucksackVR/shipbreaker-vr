using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace ShipbreakerVR
{
    // Controller profiles beyond Oculus Touch (handover of 2026-12-10, hand gestures; Raik plays with Touch Pro).
    // The game's OpenXR plugin (1.2.8, Unity 2020.3) has profiles for Oculus Touch, Index, Vive, WMR and the simple
    // controller, none for Touch Plus or Touch Pro, and cannot be updated. These two are built here as interaction features
    // of their own, the way Unity builds its Touch profile: the same actions and usages, so VrInput reads them as before,
    // plus the finger sensors those controllers have:
    //   TriggerCurl      0 the index finger pointing straight, 1 lying flat on the trigger
    //   TriggerSlide     how far the finger slid along the trigger
    //   TriggerProximity the index finger near the trigger
    //   ThumbProximity   the thumb near any of its buttons, the stick or the thumb rest
    //   ThumbrestTouch   the thumb on the thumb rest (Unity's Touch profile does not bind it)
    //   ThumbrestForce   (Touch Pro) how hard the thumb presses the rest
    // Each is offered to the runtime only with Experimente/FingerSensoren on, and binds only if the runtime has its
    // extension (XR_FB_touch_controller_pro, XR_META_touch_controller_plus); otherwise it adds nothing. Oculus Touch stays
    // as the fallback: the runtime takes the best profile it knows for the controller in hand.
    // Plain Oculus Touch gets a profile of our own too (VrTouchRestProfile, with the same switch): Unity's binds no thumb
    // rest, though the core spec has /input/thumbrest/touch; a thumb on the free space beside the buttons counted as
    // lifted (Raik, 2026-12-10: a thumbs up there). Unity's Touch profile is switched off then, so only one map claims
    // the profile. Virtual Desktop (VDXR 1.1.0, Raik's log of 2026-12-10) offers neither XR_FB_touch_controller_pro nor
    // XR_META_touch_controller_plus nor XR_FB_touch_controller_proximity: over it the thumb rest is all there is to win.
    // Valve Index and Steam Frame (Raik, 2026-12-27; Steuerung/EigeneControllerProfile, on): profiles of our own, with
    // Unity's usage names. Without them SteamVR translates both to the Touch mapping, which works, but on the Index the
    // grip then holds by the fingers' wrap round the handle (squeeze/value), high with a hand only resting on it: a
    // player grabbed walls while working switches. Ours binds the grip's force too (VrInput.IndexHolds). The Frame's
    // profile (XR_VALVE_frame_controller_interaction, Valve's own, not in the Khronos registry; the plugin is too old to
    // know it) is written after Valve's documentation and its Unity package (BSD-3, needs plugin 1.16; only the paths
    // are taken, no code). The plugin's own Index profile is switched off then, so one map claims the profile.
    // PlayStation VR2 Sense has no OpenXR profile: SteamVR offers it as Oculus Touch (compatibility mode), L1/R1 as the
    // grip; VrControllerInfo tells it apart by the system's name ('SteamVR/OpenXR : playstation_vr2') for the log.
    // Whatever the runtime offers and which profile each hand got goes to the log (OpenXR runtime ..., Input: ...).
    internal static class VrControllerProfiles
    {
        // The extensions worth knowing about for the hands, as the log names them.
        private static readonly string[] Interesting =
        {
            VrTouchProProfile.Extension, VrTouchPlusProfile.Extension, VrSteamFrameProfile.Extension, "XR_FB_touch_controller_proximity",
            "XR_EXT_hand_tracking", "XR_FB_hand_tracking_aim", "XR_EXT_hand_interaction", "XR_EXT_hand_joints_motion_range",
            "XR_FB_body_tracking", "XR_EXT_palm_pose", "XR_KHR_maintenance1",
        };

        public static void Add(OpenXRSettings settings)
        {
            var field = AccessTools.Field(typeof(OpenXRSettings), "features");
            var enabled = AccessTools.Field(typeof(OpenXRFeature), "m_enabled");
            if (VrSettings.FingerSensors.Value)
            {
                var touch = ((OpenXRFeature[])field.GetValue(settings) ?? new OpenXRFeature[0]).OfType<OculusTouchControllerProfile>().FirstOrDefault();
                if (touch != null) enabled.SetValue(touch, false);
                Add<VrTouchRestProfile>(settings, "ShipbreakerVR Touch Profile", null);
                Add<VrTouchProProfile>(settings, "ShipbreakerVR Touch Pro Profile", VrTouchProProfile.Extension);
                Add<VrTouchPlusProfile>(settings, "ShipbreakerVR Touch Plus Profile", VrTouchPlusProfile.Extension);
            }
            if (VrSettings.OwnProfiles.Value)
            {
                var features = (OpenXRFeature[])field.GetValue(settings) ?? new OpenXRFeature[0];
                foreach (var index in features.OfType<ValveIndexControllerProfile>()) enabled.SetValue(index, false);
                Add<VrIndexProfile>(settings, "ShipbreakerVR Index Profile", null);
                Add<VrSteamFrameProfile>(settings, "ShipbreakerVR Steam Frame Profile", VrSteamFrameProfile.Extension);
            }
            Add<VrControllerInfo>(settings, "ShipbreakerVR Controller Info", null);
        }

        private static void Add<T>(OpenXRSettings settings, string name, string extension) where T : OpenXRFeature
        {
            var field = AccessTools.Field(typeof(OpenXRSettings), "features");
            var features = (OpenXRFeature[])field.GetValue(settings) ?? new OpenXRFeature[0];
            if (features.Any(f => f != null && f.GetType().FullName == typeof(T).FullName)) return;
            var feature = ScriptableObject.CreateInstance<T>();
            feature.name = name;
            AccessTools.Field(typeof(OpenXRFeature), "nameUi").SetValue(feature, name);
            AccessTools.Field(typeof(OpenXRFeature), "version").SetValue(feature, "0.0.1");
            AccessTools.Field(typeof(OpenXRFeature), "m_enabled").SetValue(feature, true);
            // Asked for; the plugin enables it only if the runtime has it.
            if (extension != null) AccessTools.Field(typeof(OpenXRFeature), "openxrExtensionStrings")?.SetValue(feature, extension);
            field.SetValue(settings, features.Concat(new OpenXRFeature[] { feature }).ToArray());
            Plugin.Log.LogInfo($"OpenXR: {name} added{(extension != null ? $", asking for {extension}" : "")}");
        }

        // After VR started: the runtime and which of the interesting extensions it has and enabled.
        public static void LogRuntime()
        {
            try
            {
                var available = new HashSet<string>(OpenXRRuntime.GetAvailableExtensions() ?? new string[0]);
                var enabledNow = new HashSet<string>(OpenXRRuntime.GetEnabledExtensions() ?? new string[0]);
                var listed = string.Join(", ", Interesting.Select(each => $"{each} {(enabledNow.Contains(each) ? "on" : available.Contains(each) ? "offered" : "no")}"));
                Plugin.Log.LogInfo($"OpenXR runtime {OpenXRRuntime.name} {OpenXRRuntime.version} (API {OpenXRRuntime.apiVersion}, plugin {OpenXRRuntime.pluginVersion}): {listed}");
                var others = available.Where(each => !Interesting.Contains(each)).OrderBy(each => each);
                Plugin.Log.LogInfo($"OpenXR runtime: all {available.Count} extensions it offers: {string.Join(" ", others)}");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"OpenXR runtime: could not list its extensions ({e.GetType().Name}: {e.Message})");
            }
        }

        // From VrInput, when a hand's device turns up or changes: which profile it came through, and all it reports.
        public static void LogDevice(string hand, InputDevice device)
        {
            var names = new List<InputFeatureUsage>();
            device.TryGetFeatureUsages(names);
            Plugin.Log.LogInfo($"Input: the {hand} controller is '{device.name}' ({device.manufacturer}) through {VrControllerInfo.ProfileOf(hand)} on '{VrControllerInfo.SystemName}'{(VrControllerInfo.Psvr2 ? " (PlayStation VR2)" : VrControllerInfo.SteamFrame ? " (Steam Frame)" : "")}, it reports {string.Join(", ", names.Select(each => each.name))}");
        }
    }

    // A controller profile of our own: the actions with Unity's usage names, so VrInput reads every controller the same
    // way (CommonUsages.grip, trigger, primaryButton, ...), bound to one interaction profile. Offered only if the runtime
    // has the extension it needs (none for the core profiles); the runtime then picks, per hand, the best profile it
    // knows for the controller in hand, and the others stay unused.
    internal abstract class VrOwnProfile : OpenXRInteractionFeature
    {
        protected abstract string Profile { get; }
        protected abstract string ExtensionName { get; }
        protected abstract string MapName { get; }
        protected abstract string DeviceName { get; }
        protected abstract string Manufacturer { get; }
        // The profile's actions; Action and Sided below build them.
        protected abstract List<ActionConfig> Actions();

        private static readonly List<string> Both = new List<string> { UserPaths.leftHand, UserPaths.rightHand };

        // One action, bound to the same path on both hands.
        protected ActionConfig Action(string name, ActionType type, string usage, string path) => new ActionConfig
        {
            name = name,
            localizedName = name,
            type = type,
            usages = usage != null ? new List<string> { usage } : new List<string>(),
            bindings = new List<ActionBinding> { new ActionBinding { interactionPath = path, interactionProfileName = Profile, userPaths = Both } },
        };

        // One action, bound to a path of its own on each hand.
        protected ActionConfig Sided(string name, ActionType type, string usage, string left, string right) => new ActionConfig
        {
            name = name,
            localizedName = name,
            type = type,
            usages = new List<string> { usage },
            bindings = new List<ActionBinding>
            {
                new ActionBinding { interactionPath = left, interactionProfileName = Profile, userPaths = new List<string> { UserPaths.leftHand } },
                new ActionBinding { interactionPath = right, interactionProfileName = Profile, userPaths = new List<string> { UserPaths.rightHand } },
            },
        };

        protected override void RegisterActionMapsWithRuntime()
        {
            if (ExtensionName != null && !OpenXRRuntime.IsExtensionEnabled(ExtensionName))
            {
                Plugin.Log.LogInfo($"OpenXR: the runtime has no {ExtensionName}, no {DeviceName} profile");
                return;
            }
            var actions = Actions();
            AddActionMap(new ActionMapConfig
            {
                name = MapName,
                localizedName = DeviceName,
                desiredInteractionProfile = Profile,
                manufacturer = Manufacturer,
                serialNumber = "",
                deviceInfos = new List<DeviceConfig>
                {
                    new DeviceConfig { characteristics = InputDeviceCharacteristics.HeldInHand | InputDeviceCharacteristics.TrackedDevice | InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.Left, userPath = UserPaths.leftHand },
                    new DeviceConfig { characteristics = InputDeviceCharacteristics.HeldInHand | InputDeviceCharacteristics.TrackedDevice | InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.Right, userPath = UserPaths.rightHand },
                },
                actions = actions,
            });
            Plugin.Log.LogInfo($"OpenXR: {DeviceName} profile offered ({Profile}, {actions.Count} actions)");
        }
    }

    // The three Meta profiles: Unity's Touch actions (same names and usages), the extra sensors after them.
    internal abstract class VrMetaSensorProfile : VrOwnProfile
    {
        protected override string Manufacturer => "Oculus";
        // The extra sensors: name, type, usage, the path on both hands.
        protected abstract (string Name, ActionType Type, string Usage, string Path)[] Sensors { get; }

        protected override List<ActionConfig> Actions()
        {
            var actions = new List<ActionConfig>
            {
                Action("thumbstick", ActionType.Axis2D, "Primary2DAxis", "/input/thumbstick"),
                Action("grip", ActionType.Axis1D, "Grip", "/input/squeeze/value"),
                Action("gripPressed", ActionType.Binary, "GripButton", "/input/squeeze/value"),
                Sided("menu", ActionType.Binary, "Menu", "/input/menu/click", "/input/system/click"),
                Sided("primaryButton", ActionType.Binary, "PrimaryButton", "/input/x/click", "/input/a/click"),
                Sided("primaryTouched", ActionType.Binary, "PrimaryTouch", "/input/x/touch", "/input/a/touch"),
                Sided("secondaryButton", ActionType.Binary, "SecondaryButton", "/input/y/click", "/input/b/click"),
                Sided("secondaryTouched", ActionType.Binary, "SecondaryTouch", "/input/y/touch", "/input/b/touch"),
                Action("trigger", ActionType.Axis1D, "Trigger", "/input/trigger/value"),
                Action("triggerPressed", ActionType.Binary, "TriggerButton", "/input/trigger/value"),
                Action("triggerTouched", ActionType.Binary, "TriggerTouch", "/input/trigger/touch"),
                Action("thumbstickClicked", ActionType.Binary, "Primary2DAxisClick", "/input/thumbstick/click"),
                Action("thumbstickTouched", ActionType.Binary, "Primary2DAxisTouch", "/input/thumbstick/touch"),
                Action("thumbrestTouched", ActionType.Binary, "ThumbrestTouch", "/input/thumbrest/touch"),
                Action("devicePose", ActionType.Pose, "Device", "/input/grip/pose"),
                Action("pointer", ActionType.Pose, "Pointer", "/input/aim/pose"),
                Action("vibrate", ActionType.Vibrate, null, "/output/haptic"),
            };
            foreach (var sensor in Sensors) actions.Add(Action(sensor.Name, sensor.Type, sensor.Usage, sensor.Path));
            return actions;
        }
    }

    // Oculus Touch as Unity has it, plus the thumb rest's touch; no extension needed.
    internal class VrTouchRestProfile : VrMetaSensorProfile
    {
        protected override string Profile => "/interaction_profiles/oculus/touch_controller";
        protected override string ExtensionName => null;
        protected override string MapName => "shipbreakervrtouch";
        protected override string DeviceName => "Oculus Touch Controller OpenXR";
        protected override (string Name, ActionType Type, string Usage, string Path)[] Sensors => new (string, ActionType, string, string)[0];
    }

    internal class VrTouchProProfile : VrMetaSensorProfile
    {
        public const string Extension = "XR_FB_touch_controller_pro";
        protected override string Profile => "/interaction_profiles/facebook/touch_controller_pro";
        protected override string ExtensionName => Extension;
        protected override string MapName => "shipbreakervrtouchpro";
        protected override string DeviceName => "Touch Pro (ShipbreakerVR)";
        protected override (string Name, ActionType Type, string Usage, string Path)[] Sensors => new[]
        {
            ("triggerCurl", ActionType.Axis1D, "TriggerCurl", "/input/trigger/curl_fb"),
            ("triggerSlide", ActionType.Axis1D, "TriggerSlide", "/input/trigger/slide_fb"),
            ("triggerProximity", ActionType.Binary, "TriggerProximity", "/input/trigger/proximity_fb"),
            ("thumbProximity", ActionType.Binary, "ThumbProximity", "/input/thumb_fb/proximity_fb"),
            ("thumbrestForce", ActionType.Axis1D, "ThumbrestForce", "/input/thumbrest/force"),
        };
    }

    internal class VrTouchPlusProfile : VrMetaSensorProfile
    {
        public const string Extension = "XR_META_touch_controller_plus";
        protected override string Profile => "/interaction_profiles/meta/touch_controller_plus";
        protected override string ExtensionName => Extension;
        protected override string MapName => "shipbreakervrtouchplus";
        protected override string DeviceName => "Touch Plus (ShipbreakerVR)";
        protected override (string Name, ActionType Type, string Usage, string Path)[] Sensors => new[]
        {
            ("triggerCurl", ActionType.Axis1D, "TriggerCurl", "/input/trigger/curl_meta"),
            ("triggerSlide", ActionType.Axis1D, "TriggerSlide", "/input/trigger/slide_meta"),
            ("triggerProximity", ActionType.Binary, "TriggerProximity", "/input/trigger/proximity_meta"),
            ("thumbProximity", ActionType.Binary, "ThumbProximity", "/input/thumb_meta/proximity_meta"),
        };
    }

    // Valve Index: the core profile, every input Unity's ValveIndexControllerProfile has, but the grip's force on a usage
    // of its own (GripForce) and GripButton bound to it, so no runtime threshold on the wrap counts as holding.
    internal class VrIndexProfile : VrOwnProfile
    {
        protected override string Profile => "/interaction_profiles/valve/index_controller";
        protected override string ExtensionName => null;
        protected override string MapName => "shipbreakervrindex";
        protected override string DeviceName => "Index Controller (ShipbreakerVR)";
        protected override string Manufacturer => "Valve";

        protected override List<ActionConfig> Actions() => new List<ActionConfig>
        {
            Action("thumbstick", ActionType.Axis2D, "Primary2DAxis", "/input/thumbstick"),
            Action("trackpad", ActionType.Axis2D, "Secondary2DAxis", "/input/trackpad"),
            Action("trackpadTouched", ActionType.Binary, "Secondary2DAxisTouch", "/input/trackpad/touch"),
            Action("grip", ActionType.Axis1D, "Grip", "/input/squeeze/value"),
            Action("gripForce", ActionType.Axis1D, "GripForce", "/input/squeeze/force"),
            Action("gripPressed", ActionType.Binary, "GripButton", "/input/squeeze/force"),
            Action("primaryButton", ActionType.Binary, "PrimaryButton", "/input/a/click"),
            Action("primaryTouched", ActionType.Binary, "PrimaryTouch", "/input/a/touch"),
            Action("secondaryButton", ActionType.Binary, "SecondaryButton", "/input/b/click"),
            Action("secondaryTouched", ActionType.Binary, "SecondaryTouch", "/input/b/touch"),
            Action("trigger", ActionType.Axis1D, "Trigger", "/input/trigger/value"),
            Action("triggerPressed", ActionType.Binary, "TriggerButton", "/input/trigger/click"),
            Action("triggerTouched", ActionType.Binary, "TriggerTouch", "/input/trigger/touch"),
            Action("thumbstickClicked", ActionType.Binary, "Primary2DAxisClick", "/input/thumbstick/click"),
            Action("thumbstickTouched", ActionType.Binary, "Primary2DAxisTouch", "/input/thumbstick/touch"),
            Action("devicePose", ActionType.Pose, "Device", "/input/grip/pose"),
            Action("pointer", ActionType.Pose, "Pointer", "/input/aim/pose"),
            Action("vibrate", ActionType.Vibrate, null, "/output/haptic"),
        };
    }

    // Steam Frame: right hand A, B, X, Y and Menu; left hand a d-pad and View. The buttons are laid out as SteamVR lays
    // the Touch mapping onto the Frame, so it plays as it did without the profile: A and the d-pad's bottom are the
    // primary button (A, X on Touch), B, X, Y and the d-pad's other three the secondary (B, Y). The shoulder button is
    // left out: Valve renamed it (bumper to shoulder, Unity package 1.0.9), and one path a runtime does not know turns
    // down the whole profile. No grip force; the grip holds by its value, as on Touch.
    internal class VrSteamFrameProfile : VrOwnProfile
    {
        public const string Extension = "XR_VALVE_frame_controller_interaction";
        protected override string Profile => "/interaction_profiles/valve/frame_controller_valve";
        protected override string ExtensionName => Extension;
        protected override string MapName => "shipbreakervrframe";
        protected override string DeviceName => "Steam Frame Controller (ShipbreakerVR)";
        protected override string Manufacturer => "Valve";

        // One action, bound to several paths on each hand.
        private ActionConfig Several(string name, string usage, string[] left, string[] right)
        {
            var bindings = new List<ActionBinding>();
            foreach (var path in left) bindings.Add(new ActionBinding { interactionPath = path, interactionProfileName = Profile, userPaths = new List<string> { UserPaths.leftHand } });
            foreach (var path in right) bindings.Add(new ActionBinding { interactionPath = path, interactionProfileName = Profile, userPaths = new List<string> { UserPaths.rightHand } });
            return new ActionConfig { name = name, localizedName = name, type = ActionType.Binary, usages = new List<string> { usage }, bindings = bindings };
        }

        protected override List<ActionConfig> Actions() => new List<ActionConfig>
        {
            Action("thumbstick", ActionType.Axis2D, "Primary2DAxis", "/input/thumbstick"),
            Action("grip", ActionType.Axis1D, "Grip", "/input/squeeze/value"),
            Action("gripPressed", ActionType.Binary, "GripButton", "/input/squeeze/click"),
            Sided("menu", ActionType.Binary, "Menu", "/input/view/click", "/input/menu/click"),
            Sided("primaryButton", ActionType.Binary, "PrimaryButton", "/input/dpad_down/click", "/input/a/click"),
            Sided("primaryTouched", ActionType.Binary, "PrimaryTouch", "/input/dpad_down/touch", "/input/a/touch"),
            Several("secondaryButton", "SecondaryButton",
                new[] { "/input/dpad_left/click", "/input/dpad_up/click", "/input/dpad_right/click" },
                new[] { "/input/b/click", "/input/x/click", "/input/y/click" }),
            Several("secondaryTouched", "SecondaryTouch",
                new[] { "/input/dpad_left/touch", "/input/dpad_up/touch", "/input/dpad_right/touch" },
                new[] { "/input/b/touch", "/input/x/touch", "/input/y/touch" }),
            Action("trigger", ActionType.Axis1D, "Trigger", "/input/trigger/value"),
            Action("triggerPressed", ActionType.Binary, "TriggerButton", "/input/trigger/click"),
            Action("triggerTouched", ActionType.Binary, "TriggerTouch", "/input/trigger/touch"),
            Action("thumbstickClicked", ActionType.Binary, "Primary2DAxisClick", "/input/thumbstick/click"),
            Action("thumbstickTouched", ActionType.Binary, "Primary2DAxisTouch", "/input/thumbstick/touch"),
            Action("devicePose", ActionType.Pose, "Device", "/input/grip/pose"),
            Action("pointer", ActionType.Pose, "Pointer", "/input/aim/pose"),
            Action("vibrate", ActionType.Vibrate, null, "/output/haptic"),
        };
    }

    // Which headset and controllers there are: the system's name (xrGetSystemProperties; on SteamVR
    // 'SteamVR/OpenXR : <driver>', lighthouse for Index and Vive, oculus, playstation_vr2, cv for the Steam Frame) and
    // the interaction profile each hand got. For the log and for what depends on the controller (VrInput.ForceGrip).
    internal class VrControllerInfo : OpenXRFeature
    {
        public static string SystemName { get; private set; } = "";
        public static bool Psvr2 => Has("playstation_vr2") || Has("playstation vr2") || Has("psvr2");
        public static bool SteamFrame => SystemName.EndsWith(": cv", StringComparison.OrdinalIgnoreCase);

        private static bool Has(string part) => SystemName.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;

        private delegate int GetSystemPropertiesFn(ulong instance, ulong systemId, IntPtr properties);
        private static VrXr.GetInstanceProcAddrFn getProc;
        private static ulong instance;
        private const int TypeSystemProperties = 5;
        // XrSystemProperties: type, next, systemId, vendorId, then the name (256 chars) at byte 28.
        private const int NameAt = 28;

        protected override IntPtr HookGetInstanceProcAddr(IntPtr func)
        {
            getProc = Marshal.GetDelegateForFunctionPointer<VrXr.GetInstanceProcAddrFn>(func);
            return func;
        }

        protected override bool OnInstanceCreate(ulong xrInstance)
        {
            instance = xrInstance;
            SystemName = "";
            return true;
        }

        protected override void OnSystemChange(ulong xrSystem)
        {
            var properties = IntPtr.Zero;
            try
            {
                var get = Get<GetSystemPropertiesFn>("xrGetSystemProperties");
                if (get == null) return;
                properties = Marshal.AllocHGlobal(512);
                for (var at = 0; at < 512; at += 4) Marshal.WriteInt32(properties, at, 0);
                Marshal.WriteInt32(properties, 0, TypeSystemProperties);
                if (get(instance, xrSystem, properties) != 0) return;
                SystemName = Marshal.PtrToStringAnsi(IntPtr.Add(properties, NameAt)) ?? "";
                Plugin.Log.LogInfo($"OpenXR system: '{SystemName}'{(Psvr2 ? ", PlayStation VR2: its Sense controllers come as Oculus Touch (L1/R1 the grip)" : SteamFrame ? ", Steam Frame" : "")}");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"OpenXR system: its name could not be read ({e.GetType().Name}: {e.Message})");
            }
            finally
            {
                if (properties != IntPtr.Zero) Marshal.FreeHGlobal(properties);
            }
        }

        protected override void OnInstanceDestroy(ulong xrInstance)
        {
            instance = 0;
        }

        // The interaction profile the runtime gave a hand ("left" or "right"), as its path.
        public static string ProfileOf(string hand)
        {
            try
            {
                var profile = GetCurrentInteractionProfile(StringToPath(hand == "left" ? "/user/hand/left" : "/user/hand/right"));
                return profile == 0 ? "no profile yet" : PathToString(profile);
            }
            catch (Exception e)
            {
                return $"an unknown profile ({e.GetType().Name})";
            }
        }

        private static T Get<T>(string name) where T : Delegate
        {
            if (getProc == null || instance == 0) return null;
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
    }
}
