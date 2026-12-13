using System.Collections.Generic;
using BBI.Unity.Game;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ShipbreakerVR
{
    // Raik (2026-12-10, release 0.35.0; the wish of 2026-12-03 for the trailer's ghost ship): the helmet's lamp a few
    // degrees narrower, a little brighter and reaching a little further; and inside ships the base light a little
    // darker. Both only while VR runs: with VR off (F3) lamp and light are the game's again.
    // The lamp: the game has no code for it, an InputHandlerGameplay on the player switches it through a UnityEvent
    // (see VrToolInput.ToggleFlashlight). The spot lights below what that event acts on are the lamp; found, their cone
    // is NarrowBy degrees smaller, their intensity times Brighter and their range times Further. What the game had is
    // kept and put back. Looked for every Every seconds, as a shift brings a new player.
    // The base light: what lights a room with its lamps off is HDRP's indirect light (sky and probes). A global volume
    // of our own, above the game's, turns it down to Bild/SchiffInnenlicht per cent (60) of what the game has, faded in
    // while the player is in a room of a ship (the game's RoomOccupancy on the local player) and out again outside,
    // where the sun does the lighting anyway. 100 leaves it alone.
    internal static class VrShipLight
    {
        static VrShipLight() => VrSession.OnUnload("ship light", Release);

        private const float NarrowBy = 8f;
        private const float Brighter = 1.35f;
        private const float Further = 1.4f;
        private const float Every = 2f;
        private const float FadeTime = 1.5f;
        private const float ReflectionShare = 0.5f;

        private struct Was
        {
            public float Angle, Inner, Intensity, Range;
            public float SetAngle;
            // Where the lamp sat on its parent before it went to the switch's side of the helmet, and whether it did.
            public Vector3 Position;
            public Quaternion Rotation;
            public bool Moved;
        }

        // The lamp shines from where it is switched (Raik, 2026-12-13: "the light seems to come from the right side of
        // the helmet, but we reach for the lamp on the left: put its origin on the left of the head, where we switch
        // it by hand"): mirrored to that side of the head, at least LampSide meters out, its direction mirrored with it.
        private const float LampSide = 0.08f;

        private static readonly Dictionary<HDAdditionalLightData, Was> Lamps = new Dictionary<HDAdditionalLightData, Was>();
        private static readonly List<HDAdditionalLightData> Gone = new List<HDAdditionalLightData>();
        private static float nextLook;
        private static int lampLogs, noLampLogs;

        private static GameObject volumeObject;
        private static Volume volume;
        private static IndirectLightingController indirect;
        private static float gameDiffuse = 1f, gameReflection = 1f;
        private static bool inside;
        private static float nextRoom;
        private static World queryWorld;
        private static EntityQuery player;
        private static bool told;

        // From VrFrame, once a frame.
        public static void Update()
        {
            // Also through the menus of a shift (the pause menu shows the ship behind it): only VR off gives the game's back.
            var on = VrXr.IsRunning;
            Lamp(on);
            BaseLight(on);
        }

        private static void Lamp(bool on)
        {
            if (!on)
            {
                if (Lamps.Count > 0) RestoreLamps();
                return;
            }
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + Every;
            Gone.Clear();
            foreach (var data in Lamps.Keys)
                if (data == null) Gone.Add(data);
            foreach (var data in Gone) Lamps.Remove(data);
            foreach (var light in VrToolInput.FlashlightLights())
            {
                var data = light != null ? light.GetComponent<HDAdditionalLightData>() : null;
                if (data == null || light.type != LightType.Spot) continue;
                if (Lamps.TryGetValue(data, out var was))
                {
                    // The game set it anew (a new lamp's values): taken as its own again.
                    if (Mathf.Abs(light.spotAngle - was.SetAngle) < 0.01f) continue;
                    Lamps.Remove(data);
                }
                // Not while the eye is somewhere else than the head that carries it (a camera of the game's own): later.
                var eye = LynxCameraController.MainCameraTransform;
                if (eye != null && Vector3.Distance(eye.position, light.transform.position) > 1f * VrCamera.WorldScale) continue;
                was = new Was { Angle = light.spotAngle, Inner = data.innerSpotPercent, Intensity = data.intensity, Range = data.range };
                was.SetAngle = ShipLight.Narrowed(was.Angle, NarrowBy);
                data.SetSpotAngle(was.SetAngle, was.Inner);
                data.intensity = was.Intensity * Brighter;
                data.SetRange(was.Range * Further);
                // To the side of the head it is switched on: the left, the right for the left-handed.
                was.Position = light.transform.localPosition;
                was.Rotation = light.transform.localRotation;
                var side = "no eye to place it by";
                if (eye != null && VrCamera.WorldScale > 1e-4f)
                {
                    var from = eye.InverseTransformPoint(light.transform.position) / VrCamera.WorldScale;
                    var to = ShipLight.ToSwitchSide(from, LampSide, VrToolBelt.LeftHanded);
                    var turned = ShipLight.Mirrored(Quaternion.Inverse(eye.rotation) * light.transform.rotation, from.x * to.x < 0f);
                    light.transform.SetPositionAndRotation(eye.TransformPoint(to * VrCamera.WorldScale), eye.rotation * turned);
                    was.Moved = true;
                    side = $"from the eye it sat at ({from.x * 100f:0}, {from.y * 100f:0}, {from.z * 100f:0}) cm (right, up, forward), now at ({to.x * 100f:0}, {to.y * 100f:0}, {to.z * 100f:0})";
                }
                Lamps[data] = was;
                if (lampLogs++ < 6) Plugin.Log.LogInfo($"Ship light: the lamp '{VrUtil.Path(light.transform)}' had a cone of {was.Angle:0}° (inner {was.Inner:0} %), {was.Intensity:0.##} {data.lightUnit}{(data.enableSpotReflector ? " with reflector" : "")}, {was.Range:0.#} m; now {was.SetAngle:0}°, {was.Intensity * Brighter:0.##}, {was.Range * Further:0.#} m; {side}");
            }
            // Only where there is a switch (none in the menus).
            if (Lamps.Count == 0 && VrToolInput.FlashlightSwitches > 0 && noLampLogs++ < 3)
                Plugin.Log.LogInfo($"Ship light: no spot light found for the flashlight, the lamp stays the game's ({VrToolInput.FlashlightSwitches} switch(es), acting on: {(VrToolInput.FlashlightTargets.Length > 0 ? VrToolInput.FlashlightTargets : "nothing")})");
        }

        private static void RestoreLamps()
        {
            foreach (var pair in Lamps)
            {
                if (pair.Key == null) continue;
                pair.Key.SetSpotAngle(pair.Value.Angle, pair.Value.Inner);
                pair.Key.intensity = pair.Value.Intensity;
                pair.Key.SetRange(pair.Value.Range);
                if (pair.Value.Moved)
                {
                    pair.Key.transform.localPosition = pair.Value.Position;
                    pair.Key.transform.localRotation = pair.Value.Rotation;
                }
            }
            Lamps.Clear();
        }

        private static void BaseLight(bool on)
        {
            var percent = VrSettings.ShipBaseLight != null ? VrSettings.ShipBaseLight.Value : 100f;
            if (on && percent < 100f && Time.unscaledTime >= nextRoom)
            {
                nextRoom = Time.unscaledTime + 0.25f;
                inside = InRoom();
            }
            var wanted = on && percent < 100f && inside ? 1f : 0f;
            if (volume == null)
            {
                if (wanted <= 0f) return;
                Make();
                if (volume == null) return;
            }
            // What the game itself has, read while ours does not act.
            if (volume.weight <= 0f)
            {
                var stack = VolumeManager.instance.stack;
                var game = stack != null ? stack.GetComponent<IndirectLightingController>() : null;
                if (game != null)
                {
                    gameDiffuse = game.indirectDiffuseLightingMultiplier.value;
                    gameReflection = game.reflectionLightingMultiplier.value;
                }
            }
            indirect.indirectDiffuseLightingMultiplier.value = ShipLight.Dimmed(gameDiffuse, percent, 1f);
            indirect.reflectionLightingMultiplier.value = ShipLight.Dimmed(gameReflection, percent, ReflectionShare);
            volume.weight = Mathf.MoveTowards(volume.weight, wanted, Time.unscaledDeltaTime / FadeTime);
            if (volume.enabled != volume.weight > 0f) volume.enabled = volume.weight > 0f;
            if (wanted > 0f && !told)
            {
                told = true;
                Plugin.Log.LogInfo($"Ship light: in a room of a ship, the base light goes to {percent:0} % (the game's indirect light {gameDiffuse:0.00}, reflections {gameReflection:0.00})");
            }
        }

        private static void Make()
        {
            // On the layer the game's own volumes are on, so the cameras take it.
            var other = Object.FindObjectOfType<Volume>();
            volumeObject = new GameObject("ShipbreakerVR ship base light") { layer = other != null ? other.gameObject.layer : 0 };
            Object.DontDestroyOnLoad(volumeObject);
            volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1000f;
            volume.weight = 0f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            indirect = profile.Add<IndirectLightingController>(false);
            indirect.indirectDiffuseLightingMultiplier.overrideState = true;
            indirect.reflectionLightingMultiplier.overrideState = true;
            volume.profile = profile;
        }

        // Whether the local player is in a room of a ship (the game's RoomOccupancy).
        private static bool InRoom()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated) return false;
            var manager = world.EntityManager;
            if (queryWorld != world)
            {
                queryWorld = world;
                player = manager.CreateEntityQuery(ComponentType.ReadOnly<SingletonLocalPlayer>());
            }
            if (player.CalculateEntityCount() != 1) return false;
            var entity = player.GetSingletonEntity();
            if (!manager.HasComponent<RoomOccupancy>(entity)) return false;
            var room = manager.GetComponentData<RoomOccupancy>(entity).CurrentRoom;
            return room != Entity.Null && manager.Exists(room);
        }

        private static void Release()
        {
            RestoreLamps();
            if (volumeObject != null)
            {
                if (volume != null && volume.profile != null) Object.Destroy(volume.profile);
                Object.Destroy(volumeObject);
            }
            volumeObject = null;
            volume = null;
            indirect = null;
            told = false;
        }
    }

    // The arithmetic of VrShipLight, apart from it for the tests.
    internal static class ShipLight
    {
        // The cone a lamp gets: `by` degrees less, never under two thirds of what it had.
        internal static float Narrowed(float angle, float by) => Mathf.Max(angle - by, angle * 2f / 3f);

        // Where the lamp sits from the eye (x right, meters) once it is on the side of the head its switch is on: the
        // left, or the right for the left-handed; at least `least` out to that side.
        internal static Vector3 ToSwitchSide(Vector3 fromEye, float least, bool leftHanded)
        {
            var out_ = Mathf.Max(Mathf.Abs(fromEye.x), least);
            return new Vector3(leftHanded ? out_ : -out_, fromEye.y, fromEye.z);
        }

        // A direction (as a turn from the eye's) mirrored to the other side of the head, if `flipped`.
        internal static Quaternion Mirrored(Quaternion turn, bool flipped) =>
            flipped ? new Quaternion(turn.x, -turn.y, -turn.z, turn.w) : turn;

        // What the room's base light is turned down to, from the game's own value and the setting in per cent; the
        // reflections go only part of the way (`share`), so metal does not turn dull.
        internal static float Dimmed(float game, float percent, float share) =>
            game * Mathf.Lerp(1f, Mathf.Clamp(percent, 0f, 100f) / 100f, share);
    }
}
