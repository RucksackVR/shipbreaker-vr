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
    // darker. (Its brightness since 2026-12-14 by the option Steuerung/HelmlampeHelligkeit, 100 % the game's: Raik
    // found the 135 % it had "rather glaring" with the narrower cone, "but good to have that available too".) Both only while VR runs: with VR off (F3) lamp and light are the game's again.
    // The lamp: the game has no code for it, an InputHandlerGameplay on the player switches it through a UnityEvent
    // (see VrToolInput.ToggleFlashlight). The spot lights below what that event acts on are the lamp; found, their cone
    // is NarrowBy degrees smaller, their intensity the option's share of the game's and their range times Further. What the game had is
    // kept and put back. Looked for every Every seconds, as a shift brings a new player.
    // The base light: what lights a room with its lamps off is HDRP's indirect light (sky and probes). A global volume
    // of our own, above the game's, turns it down to Bild/SchiffInnenlicht per cent (60) of what the game has, faded in
    // while the player is in a room of a ship (the game's RoomOccupancy on the local player) and out again outside,
    // where the sun does the lighting anyway. 100 leaves it alone.
    internal static class VrShipLight
    {
        static VrShipLight() => VrSession.OnUnload("ship light", Release);

        private const float NarrowBy = 8f;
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
            public Light Light;
        }

        // The lamp shines from where it is switched (Raik, 2026-12-13: "the light seems to come from the right side of
        // the helmet, but we reach for the lamp on the left: put its origin on the left of the head, in the area where
        // we switch it by hand"). The game's own sits 56 cm right of the eye, 27 above and 9 behind it (the helmet's
        // prefab), turned 12 degrees inwards, so its beam meets the view's middle 2.6 m ahead. Here it sits at the
        // helmet's side at the outer end of the switch's zone (LampAt from the head: x to the switch's side, y up, z
        // forward, meters), level, turned inwards to meet the view's middle at the same distance. Placed in the
        // helmet's own frame (VrHelmet.Frame), which is the same whenever it is done: by the game's camera, as it
        // was first, it came out differently from one loading to the next, for in VR the head is not where that
        // camera is (log of 2026-12-14: twice taken for on the left already and left alone, twice mirrored about the
        // camera).
        private static readonly Vector3 LampAt = new Vector3(0.2f, 0.08f, 0.06f);
        private const float LampMeets = 2.6f;

        private static readonly Dictionary<HDAdditionalLightData, Was> Lamps = new Dictionary<HDAdditionalLightData, Was>();
        private static readonly List<HDAdditionalLightData> Gone = new List<HDAdditionalLightData>();
        private static float nextLook;
        private static int lampLogs, noLampLogs;
        private static float lampShare = 1f;

        // Whether the helmet lamp shines just now (a lamp found and switched on); only while VR runs.
        public static bool LampOn { get; private set; }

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
                LampOn = false;
                if (Lamps.Count > 0) RestoreLamps();
                return;
            }
            // For the HUD's pictogram: the game switches the lamp's object on and off (HelmetController.ToggleSpotlight).
            var shines = false;
            foreach (var pair in Lamps)
                shines |= pair.Value.Light != null && pair.Value.Light.isActiveAndEnabled;
            LampOn = shines;
            // The brightness set in the options, at once on the lamps known.
            var share = ShipLight.LampShare(VrSettings.HelmetLampLight != null ? VrSettings.HelmetLampLight.Value : 100f);
            if (!Mathf.Approximately(share, lampShare))
            {
                lampShare = share;
                foreach (var pair in Lamps)
                    if (pair.Key != null) pair.Key.intensity = pair.Value.Intensity * share;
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
                var before = Lamps.TryGetValue(data, out var was);
                // The game set it anew (a new lamp's values): taken as its own again; where it sat stays known.
                var fresh = !before || Mathf.Abs(light.spotAngle - was.SetAngle) >= 0.01f;
                // Its helmet may be found a moment after the lamp: then the lamp goes to its place when it is.
                var worn = VrHelmet.Frame(out var helmet, out var helmetAt, out var helmetTurn, out var helmetScale) && light.transform.IsChildOf(helmet);
                if (!fresh && (was.Moved || !worn)) continue;
                if (fresh)
                {
                    var moved = before && was.Moved;
                    var position = moved ? was.Position : light.transform.localPosition;
                    var rotation = moved ? was.Rotation : light.transform.localRotation;
                    was = new Was { Angle = light.spotAngle, Inner = data.innerSpotPercent, Intensity = data.intensity, Range = data.range, Position = position, Rotation = rotation, Moved = moved, Light = light };
                    was.SetAngle = ShipLight.Narrowed(was.Angle, NarrowBy);
                    data.SetSpotAngle(was.SetAngle, was.Inner);
                    data.intensity = was.Intensity * lampShare;
                    data.SetRange(was.Range * Further);
                }
                // To the side of the head it is switched on: the left, the right for the left-handed.
                var side = was.Moved ? "it stays where it was put" : "no helmet it is on found yet, it stays where it is";
                if (worn && !was.Moved)
                {
                    var from = ShipLight.FromHead(helmet.InverseTransformPoint(light.transform.position), helmetAt, helmetTurn, helmetScale);
                    var to = ShipLight.AtSwitch(LampAt, VrToolBelt.LeftHanded);
                    light.transform.SetPositionAndRotation(
                        helmet.TransformPoint(ShipLight.InHelmet(to, helmetAt, helmetTurn, helmetScale)),
                        helmet.rotation * ShipLight.InHelmet(ShipLight.TowardsView(to, LampMeets), helmetTurn));
                    was.Moved = true;
                    side = $"from the head it sat at ({from.x * 100f:0}, {from.y * 100f:0}, {from.z * 100f:0}) cm (right, up, forward), now at ({to.x * 100f:0}, {to.y * 100f:0}, {to.z * 100f:0}), turned {ShipLight.Inwards(to, LampMeets):0.#}° inwards";
                }
                Lamps[data] = was;
                if (lampLogs++ < 8) Plugin.Log.LogInfo(fresh
                    ? $"Ship light: the lamp '{VrUtil.Path(light.transform)}' had a cone of {was.Angle:0}° (inner {was.Inner:0} %), {was.Intensity:0.##} {data.lightUnit}{(data.enableSpotReflector ? " with reflector" : "")}, {was.Range:0.#} m; now {was.SetAngle:0}°, {was.Intensity * lampShare:0.##}, {was.Range * Further:0.#} m; {side}"
                    : $"Ship light: the lamp '{VrUtil.Path(light.transform)}', its helmet found: {side}");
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
        // The lamp's brightness as a share of the game's, from the setting in per cent.
        internal static float LampShare(float percent) => Mathf.Clamp(percent, 20f, 150f) / 100f;

        // The cone a lamp gets: `by` degrees less, never under two thirds of what it had.
        internal static float Narrowed(float angle, float by) => Mathf.Max(angle - by, angle * 2f / 3f);

        // Where the lamp sits from the head (x right, y up, z forward, meters): `place` on the side its switch is on,
        // the left, or the right for the left-handed.
        internal static Vector3 AtSwitch(Vector3 place, bool leftHanded)
        {
            var out_ = Mathf.Abs(place.x);
            return new Vector3(leftHanded ? out_ : -out_, place.y, place.z);
        }

        // How far a lamp at `from` is turned towards the view's middle to meet it `meets` meters ahead of the head, in
        // degrees (to the right positive), and that turn from the head's heading, level.
        internal static float Inwards(Vector3 from, float meets) => Mathf.Atan2(-from.x, Mathf.Max(meets - from.z, 0.01f)) * Mathf.Rad2Deg;
        internal static Quaternion TowardsView(Vector3 from, float meets)
        {
            var half = Inwards(from, meets) * Mathf.Deg2Rad * 0.5f;
            return new Quaternion(0f, Mathf.Sin(half), 0f, Mathf.Cos(half));
        }

        // Between the helmet's own frame and the head's: the helmet sits at `helmetAt` from the head, turned by
        // `helmetTurn`, at `scale`. (The turn's inverse by hand: Unity's own is native code and not there in the tests.)
        internal static Vector3 FromHead(Vector3 inHelmet, Vector3 helmetAt, Quaternion helmetTurn, Vector3 scale) =>
            helmetAt + helmetTurn * Vector3.Scale(inHelmet, scale);
        internal static Vector3 InHelmet(Vector3 fromHead, Vector3 helmetAt, Quaternion helmetTurn, Vector3 scale)
        {
            var p = Back(helmetTurn) * (fromHead - helmetAt);
            return new Vector3(p.x / Whole(scale.x), p.y / Whole(scale.y), p.z / Whole(scale.z));
        }
        internal static Quaternion InHelmet(Quaternion fromHead, Quaternion helmetTurn) => Back(helmetTurn) * fromHead;
        private static Quaternion Back(Quaternion turn) => new Quaternion(-turn.x, -turn.y, -turn.z, turn.w);
        private static float Whole(float scale) => Mathf.Abs(scale) > 1e-6f ? scale : 1f;

        // What the room's base light is turned down to, from the game's own value and the setting in per cent; the
        // reflections go only part of the way (`share`), so metal does not turn dull.
        internal static float Dimmed(float game, float percent, float share) =>
            game * Mathf.Lerp(1f, Mathf.Clamp(percent, 0f, 100f) / 100f, share);
    }
}
