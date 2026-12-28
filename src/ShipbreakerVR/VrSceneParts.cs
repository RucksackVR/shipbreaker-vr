using System.Collections.Generic;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace ShipbreakerVR
{
    // The scene's lights and input handlers, noted as they appear instead of searched for. Object.FindObjectsOfType of a
    // script type walks every script in the scene; in the bay one such search took 6 to 8 ms, and VrLampShadows and
    // VrShipLight each did one every two seconds in the same frame: a dropped frame or two every two seconds (Raik's log
    // of 2026-12-27, "Hitch: ... mod: lamp shadows 6,8 ship light 5,5"). Now Unity's own call at a component's start adds
    // it here. A full search happens only for what was there before: at the first use and after a scene came or went,
    // which are loading times. Without its patch a list falls back to searching each time, as before.
    internal static class VrSceneParts
    {
        private static readonly Noted<HDAdditionalLightData> lights = new Noted<HDAdditionalLightData>(nameof(LightEnabledPatch));
        private static readonly Noted<InputHandlerGameplay> handlers = new Noted<InputHandlerGameplay>(nameof(HandlerAwakePatch));

        // On active objects only, like FindObjectsOfType. The list is reused: read it at once, do not keep it.
        public static List<HDAdditionalLightData> Lights() => lights.Active();
        public static List<InputHandlerGameplay> InputHandlers() => handlers.Active();

        private sealed class Noted<T> where T : MonoBehaviour
        {
            private readonly string patch;
            private readonly HashSet<T> all = new HashSet<T>();
            private readonly List<T> active = new List<T>();
            private int scenes = int.MinValue;
            private int pruneAt = 256;

            public Noted(string patch) => this.patch = patch;

            // Destroyed ones are dropped here too, for a list nobody reads for long (VR off, the option off).
            public void Add(T part)
            {
                all.Add(part);
                if (all.Count < pruneAt) return;
                all.RemoveWhere(each => each == null);
                pruneAt = Mathf.Max(256, all.Count * 2);
            }

            public List<T> Active()
            {
                var now = SceneManager.sceneCount * 31 + SceneManager.GetActiveScene().handle;
                if (now != scenes || PatchReport.IsBroken(patch))
                {
                    scenes = now;
                    foreach (var part in Object.FindObjectsOfType<T>()) all.Add(part);
                }
                all.RemoveWhere(part => part == null);
                active.Clear();
                foreach (var part in all)
                    if (part.gameObject.activeInHierarchy) active.Add(part);
                return active;
            }
        }

        [HarmonyPatch(typeof(HDAdditionalLightData), "OnEnable")]
        internal static class LightEnabledPatch
        {
            private static void Postfix(HDAdditionalLightData __instance) => lights.Add(__instance);
        }

        [HarmonyPatch(typeof(InputHandlerGameplay), "Awake")]
        internal static class HandlerAwakePatch
        {
            private static void Postfix(InputHandlerGameplay __instance) => handlers.Add(__instance);
        }
    }
}
