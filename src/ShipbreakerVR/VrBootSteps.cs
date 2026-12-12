using BepInEx.Configuration;
using UnityEngine;

namespace ShipbreakerVR
{
    // The magnetic boots' steps are heard (Raik, 2026-12-10: "sounds for the steps: very dull and deep, through the suit,
    // from the feet"; 2026-12-12: needed before the teaser). Each time a foot comes down on the surface one of the
    // game's own sounds plays at that foot, louder the faster the walk; a little louder when the boots take hold and
    // when a real jump lands. The sound is one of the game's Wwise events, posted by name, so nothing is shipped: by
    // default 'sfx_player_impact_generic_medium_soft', one of the sounds the game plays inside the suit when the
    // player's body hits something (heard in vacuum too). Experimente/SchrittTon takes any other event's name, empty
    // for none; Candidates are the ones worth trying (the test build steps through them by key). Which of them is the
    // dull, deep one Raik means can only be heard, not read: his choice becomes the default.
    internal static class VrBootSteps
    {
        static VrBootSteps() => VrSession.OnUnload("boot steps", Release);

        // Raik's choice of 2026-12-13, stepping through the candidates in the headset: "the sound I have now sounds
        // really good ... a few percent quieter, it will be a little tiring in the long run" (the game's sound of its
        // mechanical hands taking hold; Trim is the few percent). The right foot plays its right-hand twin.
        internal const string Default = "sfx_mech_hands_grab_L";
        private const float Trim = 0.85f;
        internal static readonly string[] Candidates =
        {
            "sfx_player_impact_generic_medium_soft", "sfx_player_impact_padding", "sfx_player_impact_metal_heavy",
            "sfx_player_impact_metal_light", "sfx_player_impact_generic_medium", "sfx_player_impact_generic_large",
            "sfx_player_impact_generic_small", "sfx_player_impact_small", "sfx_player_impact_container_metal",
            "sfx_player_impact_door_metal_medium", "sfx_player_fol_suit_pat", "sfx_player_impact_helmet",
            "sfx_helmet_radio_knock", "sfx_mech_hands_grab_L",
        };

        // A step at no speed (standing, a foot set right) is this loud against one at Full m/s (world scale 1); taking
        // hold and landing from a jump are Heavy times a full step.
        private const float Quietest = 0.45f;
        private const float Full = 1.2f;
        private const float Heavy = 1.3f;
        // No two sounds closer together than this, in seconds (both feet set down at once would be one sound twice).
        private const float Apart = 0.08f;

        internal static ConfigEntry<string> Sound;
        private static ConfigEntry<float> loudness;
        private static bool bound;
        private static readonly GameObject[] Emitters = new GameObject[2];
        private static float lastAt = -10f;
        private static int logs;

        internal static void Bind()
        {
            if (bound || VrSettings.File == null) return;
            bound = true;
            Sound = VrSettings.Bind("Experimente", "SchrittTon", Default,
                "The game's sound for each step on the magnetic boots (the name of one of the game's sound events). Empty: none.");
            loudness = VrSettings.Bind("Experimente", "SchrittTonLautstaerke", 0.7f,
                "How loud a step on the magnetic boots is at a fast walk, 1 as loud as the game plays the sound.");
        }

        // A sound named for the left ("..._L") as its twin for the right, for the right foot.
        internal static string ForFoot(string name, int foot) =>
            (foot & 1) == 1 && name.EndsWith("_L") ? name.Substring(0, name.Length - 1) + "R" : name;

        // How loud a step is at this walking speed (m/s at world scale 1), against a step at a fast walk.
        internal static float Share(float speed) => Mathf.Lerp(Quietest, 1f, Mathf.InverseLerp(0f, Full, speed));

        // From VrMagBoots: foot `foot` (0 left, 1 right) came down at `at`, walking at `speed`.
        public static void Step(int foot, Vector3 at, float speed) => Play(foot, at, Share(speed), "a step");

        // The boots took hold, or a real jump landed: both feet, heavier.
        public static void Clamp(Vector3 at, string what) => Play(0, at, Heavy, what);

        private static void Play(int foot, Vector3 at, float share, string what)
        {
            Bind();
            var name = Sound != null ? Sound.Value : null;
            if (string.IsNullOrEmpty(name) || Time.unscaledTime - lastAt < Apart) return;
            name = ForFoot(name, foot);
            lastAt = Time.unscaledTime;
            try
            {
                var emitter = Emitters[foot & 1];
                if (emitter == null)
                {
                    emitter = new GameObject("ShipbreakerVR boot step " + (foot & 1)) { hideFlags = HideFlags.HideAndDontSave };
                    emitter.AddComponent<AkGameObj>();
                    Emitters[foot & 1] = emitter;
                }
                emitter.transform.position = at;
                var listener = VrRadioMusic.Listener();
                if (listener != null)
                    AkSoundEngine.SetGameObjectOutputBusVolume(emitter, listener, Mathf.Clamp(loudness != null ? loudness.Value : 0.7f, 0f, 4f) * share * Trim);
                var playing = AkSoundEngine.PostEvent(name, emitter);
                if (logs++ < 12)
                    Plugin.Log.LogInfo(playing != 0
                        ? $"Boot steps: '{name}' for {what}, {share:0.00} of full{(listener == null ? " (no listener found, as loud as the game's)" : "")}"
                        : $"Boot steps: the game has no sound '{name}' to play");
            }
            catch (System.Exception e)
            {
                if (logs++ < 12) Plugin.Log.LogWarning($"Boot steps: not played ({e.Message})");
            }
        }

        private static void Release()
        {
            for (var i = 0; i < Emitters.Length; i++)
            {
                if (Emitters[i] != null) Object.Destroy(Emitters[i]);
                Emitters[i] = null;
            }
        }
    }
}
