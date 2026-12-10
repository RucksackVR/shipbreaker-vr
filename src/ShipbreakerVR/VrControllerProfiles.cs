using System;
using System.Collections.Generic;
using System.Linq;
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
    // The Index profile is the plugin's own; with Experimente/IndexProfil it is switched on too (nobody here can test it).
    // Whatever the runtime offers and which profile each hand got goes to the log (OpenXR runtime ..., Input: ...).
    internal static class VrControllerProfiles
    {
        // The extensions worth knowing about for the hands, as the log names them.
        private static readonly string[] Interesting =
        {
            VrTouchProProfile.Extension, VrTouchPlusProfile.Extension, "XR_FB_touch_controller_proximity",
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
            if (VrSettings.IndexProfile.Value)
            {
                var features = (OpenXRFeature[])field.GetValue(settings) ?? new OpenXRFeature[0];
                var index = features.OfType<ValveIndexControllerProfile>().FirstOrDefault();
                if (index != null)
                {
                    enabled.SetValue(index, true);
                    Plugin.Log.LogInfo("OpenXR: Valve Index controller profile enabled (Experimente/IndexProfil)");
                }
                else Plugin.Log.LogWarning("OpenXR: no Valve Index controller profile in the settings");
            }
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
            Plugin.Log.LogInfo($"Input: the {hand} controller is '{device.name}' ({device.manufacturer}), it reports {string.Join(", ", names.Select(each => each.name))}");
        }
    }

    // The two Meta profiles: Unity's Touch actions (same names and usages), the extra sensors after them.
    internal abstract class VrMetaSensorProfile : OpenXRInteractionFeature
    {
        protected abstract string Profile { get; }
        protected abstract string ExtensionName { get; }
        protected abstract string MapName { get; }
        protected abstract string DeviceName { get; }
        // The extra sensors: name, type, usage, the path on both hands.
        protected abstract (string Name, ActionType Type, string Usage, string Path)[] Sensors { get; }

        protected override void RegisterActionMapsWithRuntime()
        {
            if (ExtensionName != null && !OpenXRRuntime.IsExtensionEnabled(ExtensionName))
            {
                Plugin.Log.LogInfo($"OpenXR: the runtime has no {ExtensionName}, no {DeviceName} profile");
                return;
            }
            var both = new List<string> { UserPaths.leftHand, UserPaths.rightHand };
            ActionConfig Action(string name, ActionType type, string usage, string path) => new ActionConfig
            {
                name = name,
                localizedName = name,
                type = type,
                usages = usage != null ? new List<string> { usage } : new List<string>(),
                bindings = new List<ActionBinding> { new ActionBinding { interactionPath = path, interactionProfileName = Profile, userPaths = both } },
            };
            ActionConfig Sided(string name, string usage, string left, string right) => new ActionConfig
            {
                name = name,
                localizedName = name,
                type = ActionType.Binary,
                usages = new List<string> { usage },
                bindings = new List<ActionBinding>
                {
                    new ActionBinding { interactionPath = left, interactionProfileName = Profile, userPaths = new List<string> { UserPaths.leftHand } },
                    new ActionBinding { interactionPath = right, interactionProfileName = Profile, userPaths = new List<string> { UserPaths.rightHand } },
                },
            };
            var actions = new List<ActionConfig>
            {
                Action("thumbstick", ActionType.Axis2D, "Primary2DAxis", "/input/thumbstick"),
                Action("grip", ActionType.Axis1D, "Grip", "/input/squeeze/value"),
                Action("gripPressed", ActionType.Binary, "GripButton", "/input/squeeze/value"),
                Sided("menu", "Menu", "/input/menu/click", "/input/system/click"),
                Sided("primaryButton", "PrimaryButton", "/input/x/click", "/input/a/click"),
                Sided("primaryTouched", "PrimaryTouch", "/input/x/touch", "/input/a/touch"),
                Sided("secondaryButton", "SecondaryButton", "/input/y/click", "/input/b/click"),
                Sided("secondaryTouched", "SecondaryTouch", "/input/y/touch", "/input/b/touch"),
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
            AddActionMap(new ActionMapConfig
            {
                name = MapName,
                localizedName = DeviceName,
                desiredInteractionProfile = Profile,
                manufacturer = "Oculus",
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
}
