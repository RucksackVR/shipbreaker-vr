using System.Collections.Generic;
using BBI.Unity.Game;
using BepInEx.Configuration;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UI;

namespace ShipbreakerVR
{
    // Fitting the tools in the game itself (Raik, 2026-12-27): instead of switching an option on, going back into the
    // game, fitting and switching it off again, a row in the VR options starts the fitting. The options and the pause
    // menu close and the player is put on a platform of its own (VrAdjustDeck) Above metres over where a shift starts
    // (the game's RespawnLocation), in the sun, in front of a mirror, facing the station. The world runs on; the
    // player's body is held still there (kinematic: no thrust, no climbing, no magnetic boots), the oxygen is not used
    // (the game's InvulnerableOxygen on the player) and the shift's clock stands (the game's TimerPausedByTrigger on the
    // session, as TriggerableStopShiftTimer does). In the mirror the helmet shows, which the player's own view leaves
    // out. Above the mirror a panel in the options' font and colours tells what to do, with three buttons worked by a
    // laser from either hand and its trigger: reset (the mod's places), undo (the last change) and close. Closing puts
    // the player back where they were, at rest, and opens the pause menu and the VR options again, on the tab left.
    // Modes: the tools' grip in the hands (VrToolFit), the tools' places on the body (VrToolPlace) and the hands' place
    // against the controllers (VrHandFit).
    internal static class VrAdjust
    {
        public enum Mode { None, ToolGrip, ToolPlace, HandPlace }

        private enum Phase { None, Leaving, Arriving, Active, Returning }

        static VrAdjust() => VrSession.OnUnload("adjust mode", Abort);

        private static Mode mode;
        private static Phase phase;
        private static float phaseSince;
        private static int menu = -1;
        private static TMP_FontAsset font;
        private static Color textColor = new Color(0.92f, 0.92f, 0.9f, 1f);

        // What the options' look gives the panel; the accent is the game's yellow (VrMenuPointer.SpotOn).
        private static readonly Color Back = new Color(0.04f, 0.05f, 0.06f, 0.92f);
        private static readonly Color ButtonBack = new Color(0.16f, 0.17f, 0.19f, 1f);
        private static readonly Color Accent = new Color(1f, 0.764f, 0f, 1f);
        private static readonly Color BeamColor = new Color(0.2f, 0.8f, 1f, 1f);

        // Where the player was, and what the mod changed on the player and the session, to give it back.
        private static Rigidbody body;
        private static Vector3 wasAt;
        private static Quaternion wasTurned;
        private static Quaternion wasPlayspace;
        private static bool wasKinematic;
        private static RigidbodyInterpolation wasInterpolation;
        private static CollisionDetectionMode wasDetection;
        private static Entity player = Entity.Null;
        private static Entity session = Entity.Null;
        private static bool addedOxygen, addedClock;
        private static bool releaseBody;

        public static bool Is(Mode m) => phase == Phase.Active && mode == m;
        // From leaving the menus until back where the player was: the body is not moved by anything else then.
        public static bool On => phase == Phase.Arriving || phase == Phase.Active;

        private static string L(string en, string de) => VrOptions.L(en, de);

        // From an options row: leaves the menus and starts fitting.
        public static void Start(Mode m)
        {
            if (!VrXr.IsRunning || phase != Phase.None) return;
            mode = m;
            menu = VrOptionsMenu.Menu;
            TakeLook();
            Set(Phase.Leaving);
            var open = VrOptionsTab.Open;
            if (open != null) open.TryGoBack();
            Plugin.Log.LogInfo($"Adjust: {mode} starts from VR menu {menu}, leaving the options");
        }

        // From VrFrame right after VrInput: leaving and coming back, the player held on the platform, the panel worked.
        public static void Update()
        {
            if (releaseBody) ReleaseBody();
            if (phase == Phase.None) return;
            var state = GameSession.CurrentGameState;
            var since = Time.unscaledTime - phaseSince;
            switch (phase)
            {
                case Phase.Leaving:
                    if (state == GameSession.GameState.Gameplay)
                    {
                        if (ToPlatform()) Set(Phase.Arriving);
                        else Set(Phase.None);
                        return;
                    }
                    var pause = PauseMenuController.Instance;
                    if (VrOptionsTab.Open == null && pause != null && pause.IsShowing) pause.HidePauseMenu();
                    if (since > 4f)
                    {
                        Plugin.Log.LogWarning($"Adjust: could not leave the menus ({state}), stopped");
                        Set(Phase.None);
                    }
                    return;
                case Phase.Returning:
                    var shown = PauseMenuController.Instance;
                    if (state == GameSession.GameState.Paused && shown != null && shown.IsShowing && since > 0.2f)
                    {
                        var opened = VrOptionsMenu.Open(menu);
                        Plugin.Log.LogInfo($"Adjust: back in the pause menu, VR options {(opened ? "opened" : "not found")}");
                        Set(Phase.None);
                    }
                    else if (since > 4f)
                    {
                        Plugin.Log.LogWarning($"Adjust: the pause menu did not open ({state}), left in the game");
                        Set(Phase.None);
                    }
                    return;
            }
            if (state != GameSession.GameState.Gameplay || !VrXr.IsRunning)
            {
                Plugin.Log.LogInfo($"Adjust: {mode} ends, the game went to {state}");
                PutBack();
                Set(Phase.None);
                return;
            }
            Hold();
            if (phase == Phase.Arriving)
            {
                // The rig follows the body a frame later: once it is there, the eyes are put exactly at their place (they
                // may have been away from the game's camera in the room), then the mirror is placed.
                if (!stands && since > 0.15f) StandUp();
                else if (since > 0.35f) Begin();
                return;
            }
            if (mode == Mode.HandPlace) VrHandFit.Update();
            Track();
            VrAdjustMirror.Update();
            Panel.Update();
        }

        private static void Set(Phase p)
        {
            phase = p;
            phaseSince = Time.unscaledTime;
        }

        // How far the platform is above where a shift starts, in m: the first of these where nothing is in the way and the
        // sun reaches (Raik: 30 to 40).
        private static readonly float[] Above = { 35f, 40f, 30f };
        private const string StationName = "PRF_Hab_Entry";
        private static Vector3 deck;
        private static Quaternion deckTurn;
        private static bool stands;

        private static Vector3 EyesAt => deck + deckTurn * new Vector3(0f, VrMagBoots.StandHeight, VrAdjustDeck.StandAt);

        // Where the platform is: over the start, its wide side to the station's middle (the way in to the Hab).
        private static void ChoosePlace(Vector3 start, Quaternion startTurn)
        {
            var station = FindActive(StationName);
            var way = station != null ? Vector3.ProjectOnPlane(station.position - start, Vector3.up) : Vector3.zero;
            // Straight along the bay, as the game's platform lies: the door is a little to the side of the start.
            var back = Vector3.ProjectOnPlane(-(startTurn * Vector3.forward), Vector3.up);
            if (way.sqrMagnitude < 0.25f || Vector3.Angle(way, back) < 20f) way = back;
            if (way.sqrMagnitude < 0.01f) way = Vector3.forward;
            deckTurn = Quaternion.LookRotation(way.normalized, Vector3.up);
            var sun = Vector3.zero;
            var brightest = 0f;
            foreach (var light in Object.FindObjectsOfType<Light>())
                if (light.type == LightType.Directional && light.isActiveAndEnabled && light.intensity > brightest)
                {
                    brightest = light.intensity;
                    sun = -light.transform.forward;
                }
            var told = "";
            var found = false;
            foreach (var above in Above)
            {
                var at = start + Vector3.up * above;
                var free = !Physics.CheckBox(at + Vector3.up * 1.5f, new Vector3(4f, 2f, 4f), deckTurn, ~0, QueryTriggerInteraction.Ignore);
                var sunny = sun == Vector3.zero || !Physics.Raycast(at + Vector3.up * 1.5f, sun, out _, 500f, ~0, QueryTriggerInteraction.Ignore);
                told += $" {above:0} m {(free ? "free" : "blocked")}, {(sunny ? "in the sun" : "in shadow")};";
                if (!free || !sunny) continue;
                deck = at;
                found = true;
                break;
            }
            if (!found) deck = start + Vector3.up * Above[0];
            Plugin.Log.LogInfo($"Adjust: platform over the start:{told} facing {deckTurn * Vector3.forward}, the sun from {sun}, station {(station != null ? $"'{station.name}'" : "not found")}");
        }

        // The eyes exactly at their place over the deck, wherever in the room the head is.
        private static void StandUp()
        {
            stands = true;
            var head = VrCamera.Instance != null && VrCamera.Instance.Camera != null ? VrCamera.Instance.Camera.transform : null;
            if (head == null || body == null) return;
            var off = EyesAt - head.position;
            body.transform.position += off;
            Plugin.Log.LogInfo($"Adjust: the eyes put {off.magnitude * 100f:0} cm further, {VrMagBoots.StandHeight:0.00} m over the deck");
        }

        // The player onto the platform, held there; oxygen and the shift's clock stopped.
        private static bool ToPlatform()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null || VrCamera.Instance == null) return Fail("no entity world or VR camera");
            var manager = world.EntityManager;
            var players = manager.CreateEntityQuery(ComponentType.ReadOnly<SingletonLocalPlayer>());
            if (players.CalculateEntityCount() != 1) return Fail("no player entity");
            player = players.GetSingletonEntity();
            if (!manager.HasComponent<RespawnLocation>(player)) return Fail("no respawn place");
            var spot = manager.GetComponentData<RespawnLocation>(player);
            var shape = manager.HasComponent<Transform>(player) ? manager.GetComponentObject<Transform>(player) : null;
            body = manager.HasComponent<Rigidbody>(player) ? manager.GetComponentObject<Rigidbody>(player) : null;
            if (shape == null || body == null) return Fail("no player body");
            Main.EventSystem.Post(ForceReleaseEvent.GetEvent(ForceReleaseEvent.ReleaseState.HandsAndGrapple, null));
            wasAt = shape.position;
            wasTurned = shape.rotation;
            wasPlayspace = VrCamera.Instance.Playspace;
            wasKinematic = body.isKinematic;
            wasInterpolation = body.interpolation;
            wasDetection = body.collisionDetectionMode;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            if (!body.isKinematic)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.isKinematic = true;
            ChoosePlace(spot.Position, spot.Rotation);
            stands = false;
            VrAdjustDeck.Build(deck, deckTurn);
            shape.position = EyesAt;
            shape.rotation = deckTurn;
            // Upright on the horizon and straight at the mirror, whichever way the head is turned in the room.
            VrBody.Place(deckTurn * Quaternion.Inverse(VrCamera.Yaw(VrCamera.Instance.HeadRotation)));
            addedOxygen = !manager.HasComponent<InvulnerableOxygen>(player);
            if (addedOxygen) manager.AddComponent<InvulnerableOxygen>(player);
            var sessions = manager.CreateEntityQuery(ComponentType.ReadOnly<SingletonSessionEntity>());
            session = sessions.CalculateEntityCount() == 1 ? sessions.GetSingletonEntity() : Entity.Null;
            addedClock = session != Entity.Null && !manager.HasComponent<TimerPausedByTrigger>(session);
            if (addedClock) manager.AddComponentData(session, default(TimerPausedByTrigger));
            Plugin.Log.LogInfo($"Adjust: {mode}, the player put from {wasAt} onto the platform at {deck}; oxygen {(addedOxygen ? "stopped" : "already stopped")}, shift clock {(addedClock ? "stopped" : session == Entity.Null ? "not found" : "already stopped")}");
            return true;
        }

        private static bool Fail(string why)
        {
            Plugin.Log.LogWarning($"Adjust: cannot go to the platform ({why}), stopped");
            return false;
        }

        // The body stays where it was put, whatever pushes it.
        private static void Hold()
        {
            if (body != null && !body.isKinematic) body.isKinematic = true;
        }

        private static void Begin()
        {
            Set(Phase.Active);
            Undo.Clear();
            Known.Clear();
            foreach (var entry in Entries()) Known[entry] = entry.Value;
            var head = VrCamera.Instance != null && VrCamera.Instance.Camera != null ? VrCamera.Instance.Camera.transform : null;
            if (head == null)
            {
                Close();
                return;
            }
            var scale = VrCamera.WorldScale;
            var up = Vector3.up;
            var forward = deckTurn * Vector3.forward;
            // Standing on the deck; sideways where the eyes are, so one looks straight into it.
            var side = deckTurn * Vector3.right;
            var centre = deck + forward * VrAdjustDeck.MirrorAt + side * Vector3.Dot(head.position - deck, side)
                + up * ((VrAdjustMirror.Height / 2f + 0.03f) * scale);
            VrAdjustMirror.Place(centre, forward, up, scale);
            Panel.Build(centre + up * ((VrAdjustMirror.Height / 2f + PanelGap + Panel.Height / 2f) * scale), forward, up, scale);
            Plugin.Log.LogInfo($"Adjust: {mode} on the platform, mirror {Vector3.Distance(centre, head.position):0.0} m away");
        }

        // The panel over the mirror, in m at world scale 1.
        private const float PanelGap = 0.05f;

        private static Transform FindActive(string name)
        {
            foreach (var t in Object.FindObjectsOfType<Transform>())
                if (t.name.StartsWith(name, System.StringComparison.Ordinal)) return t;
            return null;
        }

        // Back where the player was, at rest; oxygen and the clock as before.
        private static void PutBack()
        {
            VrHandFit.End();
            VrAdjustMirror.Remove();
            Panel.Remove();
            VrAdjustDeck.Remove();
            var world = World.DefaultGameObjectInjectionWorld;
            if (world != null)
            {
                var manager = world.EntityManager;
                if (addedOxygen && manager.Exists(player) && manager.HasComponent<InvulnerableOxygen>(player)) manager.RemoveComponent<InvulnerableOxygen>(player);
                if (addedClock && manager.Exists(session) && manager.HasComponent<TimerPausedByTrigger>(session)) manager.RemoveComponent<TimerPausedByTrigger>(session);
            }
            addedOxygen = addedClock = false;
            if (body != null)
            {
                Main.EventSystem.Post(ForceReleaseEvent.GetEvent(ForceReleaseEvent.ReleaseState.HandsAndGrapple, null));
                body.transform.position = wasAt;
                body.transform.rotation = wasTurned;
                VrBody.Place(wasPlayspace);
                // As the game does after its teleport: kinematic for a physics step, then at rest.
                releaseBody = true;
                releaseAfter = Time.frameCount + 2;
                Plugin.Log.LogInfo($"Adjust: the player put back at {wasAt}");
            }
        }

        private static int releaseAfter;

        private static void ReleaseBody()
        {
            if (Time.frameCount < releaseAfter) return;
            releaseBody = false;
            if (body == null) return;
            body.isKinematic = wasKinematic;
            if (!body.isKinematic)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.interpolation = wasInterpolation;
            body.collisionDetectionMode = wasDetection;
            body = null;
        }

        private static void Close()
        {
            Plugin.Log.LogInfo($"Adjust: {mode} closed, back to the VR options");
            PutBack();
            VrMenuInput.PauseRequested = true;
            Set(Phase.Returning);
        }

        private static void Abort()
        {
            if (On) PutBack();
            if (releaseBody)
            {
                releaseAfter = 0;
                ReleaseBody();
            }
            Set(Phase.None);
        }

        // The options' font and text colour, as the panel's.
        private static void TakeLook()
        {
            var open = VrOptionsTab.Open;
            if (open == null) return;
            foreach (var text in open.GetComponentsInChildren<TextMeshProUGUI>(false))
            {
                if (text.font == null || string.IsNullOrEmpty(text.text)) continue;
                font = text.font;
                textColor = text.color;
                textColor.a = 1f;
                return;
            }
        }

        // The settings this mode changes, for undo and reset.
        private static IEnumerable<ConfigEntry<string>> Entries() =>
            mode == Mode.ToolGrip ? VrToolFit.Entries : mode == Mode.ToolPlace ? VrToolPlace.Entries : mode == Mode.HandPlace ? VrHandFit.Entries : new ConfigEntry<string>[0];

        private static readonly Dictionary<ConfigEntry<string>, string> Known = new Dictionary<ConfigEntry<string>, string>();
        private static readonly Stack<List<KeyValuePair<ConfigEntry<string>, string>>> Undo = new Stack<List<KeyValuePair<ConfigEntry<string>, string>>>();

        // Each change stored by fitting (a tool let go) is one step to undo.
        private static void Track()
        {
            List<KeyValuePair<ConfigEntry<string>, string>> step = null;
            foreach (var entry in Entries())
            {
                if (!Known.TryGetValue(entry, out var was)) was = entry.Value;
                if (was == entry.Value) continue;
                (step = step ?? new List<KeyValuePair<ConfigEntry<string>, string>>()).Add(new KeyValuePair<ConfigEntry<string>, string>(entry, was));
                Known[entry] = entry.Value;
            }
            if (step != null) Undo.Push(step);
        }

        private static void UndoLast()
        {
            if (Undo.Count == 0) return;
            foreach (var change in Undo.Pop())
            {
                change.Key.Value = change.Value;
                Known[change.Key] = change.Value;
            }
            Plugin.Log.LogInfo($"Adjust: last change undone, {Undo.Count} left");
        }

        private static void Reset()
        {
            var step = new List<KeyValuePair<ConfigEntry<string>, string>>();
            foreach (var entry in Entries())
            {
                var standard = (string)entry.DefaultValue;
                if (entry.Value == standard) continue;
                step.Add(new KeyValuePair<ConfigEntry<string>, string>(entry, entry.Value));
                entry.Value = standard;
                Known[entry] = standard;
            }
            if (step.Count > 0) Undo.Push(step);
            Plugin.Log.LogInfo($"Adjust: {step.Count} place(s) reset to the mod's");
        }

        // The panel above the mirror: what to do, and the buttons, worked by a laser from either hand.
        private static class Panel
        {
            public const float Width = 1.5f;
            public const float Height = 0.5f;
            // Canvas units per meter.
            private const float Units = 1000f;
            private static GameObject root;
            private static RectTransform canvas;
            private static readonly List<(RectTransform Rect, Image Image, System.Action Run)> Buttons = new List<(RectTransform, Image, System.Action)>();
            private static Transform beam;
            private static Material beamMaterial;

            public static void Build(Vector3 centre, Vector3 forward, Vector3 up, float scale)
            {
                Remove();
                root = new GameObject("ShipbreakerVR Adjust Panel");
                root.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(forward, up));
                root.transform.localScale = Vector3.one * (scale / Units);
                var made = root.AddComponent<Canvas>();
                made.renderMode = RenderMode.WorldSpace;
                canvas = (RectTransform)root.transform;
                canvas.sizeDelta = new Vector2(Width * Units, Height * Units);
                Box(root.transform, "Back", new Rect(-Width * Units / 2f, -Height * Units / 2f, Width * Units, Height * Units), Back);
                var title = mode == Mode.ToolGrip ? L("Adjust tool grip", "Werkzeuggriff justieren")
                    : mode == Mode.HandPlace ? L("Adjust hand position", "Handposition anpassen") : L("Place tools on the body", "Werkzeugposition anpassen");
                var how = mode == Mode.ToolGrip && VrToolFit.PrefersOneHand
                    ? L("Draw a tool from your body, hold it in front of you and let go: it stays there. Take hold of it anew as it should lie in your hand: that is your grip from then on. Once it fits, put it away. Charges and detonator are moved with the other hand.",
                        "Zieh ein Werkzeug vom Körper, halte es vor dich und lass los: Es bleibt dort. Greif es neu, wie es in der Hand liegen soll: Das ist ab dann dein Griff. Passt er, steck es weg. Sprengsatz und Zünder bewegst du mit der anderen Hand.")
                    : mode == Mode.ToolGrip
                    ? L("Draw a tool from your body. Squeeze the other hand's grip at the tool to take it and move it until it sits right in your hand: where you let go, it stays.",
                        "Zieh ein Werkzeug vom Körper. Drück die Greiftaste der anderen Hand am Werkzeug, um es zu greifen, und bewege es, bis es richtig in der Hand sitzt: Wo du loslässt, bleibt es.")
                    : mode == Mode.HandPlace
                    ? L("Hold the grip: your hand in the game stays where it is and you see your controller. Move the controller until it lies in the hand as it does in your real one, then let go. Each hand by itself.",
                        "Halte die Greiftaste: Deine Hand im Spiel bleibt stehen, und du siehst deinen Controller. Bewege ihn, bis er so in der Hand liegt wie in deiner echten, dann lass los. Jede Hand für sich.")
                    : L("Squeeze the grip anywhere on a tool on your body and move it where you want it, also behind your back. The other hand can take hold too, to change your grip. Once both let go, it stays there and is drawn from there.",
                        "Drück die Greiftaste irgendwo an einem Werkzeug am Körper und bewege es, wohin du willst, auch hinter den Rücken. Die andere Hand kann mit zugreifen, zum Umgreifen. Sind beide Hände offen, bleibt es dort und wird von dort gezogen.");
                var w = Width * Units;
                var h = Height * Units;
                Text(root.transform, title.ToUpperInvariant(), new Rect(-w / 2f + 30f, h / 2f - 90f, w - 60f, 70f), 46f, Accent, TextAlignmentOptions.Left);
                Text(root.transform, how + "\n" + L("Point at a button and pull the trigger.", "Zeig auf einen Knopf und drück den Trigger."),
                    new Rect(-w / 2f + 30f, -40f, w - 60f, 150f), 30f, textColor, TextAlignmentOptions.TopLeft);
                var labels = new List<string> { L("Reset", "Zurücksetzen"), L("Undo last change", "Letzte Änderung rückgängig"), L("Close", "Schließen") };
                var runs = new List<System.Action> { Reset, UndoLast, Close };
                if (mode == Mode.ToolGrip)
                {
                    // Shows how the tools are fitted now; pressed, the other way.
                    labels.Insert(0, VrToolFit.PrefersOneHand ? L("Adjusting: one-handed", "Justieren: einhändig") : L("Adjusting: two-handed", "Justieren: zweihändig"));
                    runs.Insert(0, () =>
                    {
                        VrToolFit.SwitchHands();
                        Build(centre, forward, up, scale);
                    });
                }
                const float gap = 30f;
                var bw = (w - (labels.Count + 1) * gap) / labels.Count;
                for (var i = 0; i < labels.Count; i++)
                {
                    var area = new Rect(-w / 2f + gap + i * (bw + gap), -h / 2f + gap, bw, 100f);
                    var image = Box(root.transform, "Button", area, ButtonBack);
                    Text(image.transform, labels[i], new Rect(-bw / 2f, -50f, bw, 100f), 32f, textColor, TextAlignmentOptions.Center);
                    Buttons.Add(((RectTransform)image.transform, image, runs[i]));
                }
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(cube.GetComponent<Collider>());
                cube.name = "ShipbreakerVR Adjust Beam";
                beamMaterial = VrAdjustMirror.Unlit(BeamColor, null);
                var renderer = cube.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = beamMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                beam = cube.transform;
                beam.gameObject.SetActive(false);
            }

            private static Image Box(Transform parent, string name, Rect area, Color color)
            {
                var made = new GameObject(name);
                made.transform.SetParent(parent, false);
                var rect = made.AddComponent<RectTransform>();
                rect.sizeDelta = area.size;
                rect.anchoredPosition = area.center;
                var image = made.AddComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
                return image;
            }

            private static void Text(Transform parent, string text, Rect area, float size, Color color, TextAlignmentOptions align)
            {
                var made = new GameObject("Text");
                made.transform.SetParent(parent, false);
                var rect = made.AddComponent<RectTransform>();
                rect.sizeDelta = area.size;
                rect.anchoredPosition = area.center;
                var shown = made.AddComponent<TextMeshProUGUI>();
                if (font != null) shown.font = font;
                shown.text = text;
                shown.fontSize = size;
                shown.color = color;
                shown.alignment = align;
                shown.enableWordWrapping = true;
                shown.raycastTarget = false;
            }

            public static void Update()
            {
                if (root == null) return;
                var hovered = -1;
                VrInput.Hand pointing = null;
                Vector3 from = Vector3.zero, to = Vector3.zero;
                foreach (var hand in new[] { VrInput.Right, VrInput.Left })
                {
                    if (!Aim(hand, out var origin, out var way)) continue;
                    var plane = new Plane(-root.transform.forward, root.transform.position);
                    if (!plane.Raycast(new Ray(origin, way), out var distance) || distance <= 0f) continue;
                    var hit = origin + way * distance;
                    var local = canvas.InverseTransformPoint(hit);
                    if (Mathf.Abs(local.x) > Width * Units / 2f || Mathf.Abs(local.y) > Height * Units / 2f) continue;
                    pointing = hand;
                    from = origin;
                    to = hit;
                    for (var i = 0; i < Buttons.Count; i++)
                        if (Buttons[i].Rect.rect.Contains(Buttons[i].Rect.InverseTransformPoint(hit))) hovered = i;
                    break;
                }
                for (var i = 0; i < Buttons.Count; i++) Buttons[i].Image.color = i == hovered ? Accent : ButtonBack;
                ShowBeam(pointing != null, from, to);
                if (pointing == null || hovered < 0) return;
                if (pointing.AdjustTriggerPressed)
                {
                    pointing.Buzz(0.4f, 0.04f);
                    Buttons[hovered].Run();
                }
            }

            private static bool Aim(VrInput.Hand hand, out Vector3 origin, out Vector3 way)
            {
                origin = way = Vector3.zero;
                var rig = VrCamera.Instance != null ? VrCamera.Instance.transform.parent : null;
                if (rig == null || !hand.Valid || !hand.TryGetPointerPose(out var at, out var turn, out _)) return false;
                origin = rig.TransformPoint(at);
                way = rig.rotation * turn * Vector3.forward;
                return true;
            }

            private static void ShowBeam(bool show, Vector3 from, Vector3 to)
            {
                if (beam == null) return;
                if (beam.gameObject.activeSelf != show) beam.gameObject.SetActive(show);
                if (!show) return;
                var width = 0.005f * VrCamera.WorldScale;
                beam.position = (from + to) / 2f;
                beam.rotation = Quaternion.LookRotation(to - from);
                beam.localScale = new Vector3(width, width, (to - from).magnitude);
            }

            public static void Remove()
            {
                if (root != null) Object.Destroy(root);
                if (beam != null) Object.Destroy(beam.gameObject);
                if (beamMaterial != null) Object.Destroy(beamMaterial);
                root = null;
                canvas = null;
                beam = null;
                beamMaterial = null;
                Buttons.Clear();
            }
        }
    }

    // The mirror of the fitting (VrAdjust), as Raik's local test mirror (VrSuitLocal): 1.5 m wide and 2.5 m high, a
    // camera of its own at the head's mirror image looks through the mirror's frame (an off-centre frustum, its near
    // plane the mirror's), one picture from between the eyes, shown flat on the mirror like a screen.
    internal static class VrAdjustMirror
    {
        public const float Width = 1.5f;
        public const float Height = 2.5f;
        private static GameObject placed;
        private static Transform surface;
        private static Camera camera;
        private static RenderTexture picture;
        private static Material look;
        private static float size = 1f;
        private static bool helmetShown;

        public static void Place(Vector3 centre, Vector3 forward, Vector3 up, float scale)
        {
            Remove();
            try
            {
                size = scale;
                placed = new GameObject("ShipbreakerVR Adjust Mirror");
                placed.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(forward, up));
                // Unity's quad shows its face against its +z, to the player; its picture's left and right swapped (the
                // camera behind the mirror sees the world the other way round)
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.Destroy(quad.GetComponent<Collider>());
                quad.name = "ShipbreakerVR Adjust Mirror Surface";
                quad.transform.SetParent(placed.transform, false);
                quad.transform.localScale = new Vector3(Width * scale, Height * scale, 1f);
                var filter = quad.GetComponent<MeshFilter>();
                var mesh = Object.Instantiate(filter.sharedMesh);
                mesh.hideFlags = HideFlags.HideAndDontSave;
                var uv = mesh.uv;
                for (var i = 0; i < uv.Length; i++) uv[i] = new Vector2(1f - uv[i].x, uv[i].y);
                mesh.uv = uv;
                filter.sharedMesh = mesh;
                surface = quad.transform;
                picture = new RenderTexture(900, 1500, 24, RenderTextureFormat.ARGBHalf) { name = "ShipbreakerVR adjust mirror" };
                picture.Create();
                var renderer = quad.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = look = Unlit(Color.white, picture);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var eye = new GameObject("ShipbreakerVR Adjust Mirror Camera");
                eye.transform.SetParent(placed.transform, false);
                camera = eye.AddComponent<Camera>();
                camera.targetTexture = picture;
                camera.stereoTargetEye = StereoTargetEyeMask.None;
                var hd = eye.AddComponent<HDAdditionalCameraData>();
                hd.xrRendering = false;
                hd.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
                camera.enabled = false;
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning($"Adjust: no mirror ({e})");
                Remove();
            }
        }

        // Unlit, a colour or a picture as it is: a loaded HDRP/Unlit material copied and made opaque if there is one,
        // else the shader itself, else UI/Default (as the local mirror's, whose first try took over an additive glow).
        public static Material Unlit(Color color, Texture texture)
        {
            Material source = null;
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null || m.shader == null || m.shader.name != "HDRP/Unlit") continue;
                // Not a glow: the first try copied 'M_FX_Glow_Red_01' and the mirror shone red (Raik, 2026-12-27).
                if (m.name.IndexOf("glow", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (source == null) source = m;
                if (m.renderQueue < 2500 && (!m.HasProperty("_SurfaceType") || m.GetFloat("_SurfaceType") == 0f)) { source = m; break; }
            }
            Material made;
            if (source != null)
            {
                made = new Material(source) { name = "ShipbreakerVR adjust", hideFlags = HideFlags.HideAndDontSave };
                foreach (var k in made.shaderKeywords) made.DisableKeyword(k);
            }
            else
            {
                var shader = Shader.Find("HDRP/Unlit");
                if (shader == null)
                    return new Material(Shader.Find("UI/Default")) { name = "ShipbreakerVR adjust", mainTexture = texture, color = color, hideFlags = HideFlags.HideAndDontSave };
                made = new Material(shader) { name = "ShipbreakerVR adjust", hideFlags = HideFlags.HideAndDontSave };
            }
            Opaque(made);
            made.SetTexture("_UnlitColorMap", texture);
            made.SetTextureScale("_UnlitColorMap", Vector2.one);
            made.SetTextureOffset("_UnlitColorMap", Vector2.zero);
            made.SetColor("_UnlitColor", color);
            // Whatever was copied, no light of its own over the picture.
            foreach (var glow in new[] { "_EmissiveColor", "_EmissiveColorLDR", "_EmissionColor" })
                if (made.HasProperty(glow)) made.SetColor(glow, Color.black);
            if (made.HasProperty("_EmissiveColorMap")) made.SetTexture("_EmissiveColorMap", null);
            if (made.HasProperty("_EmissiveIntensity")) made.SetFloat("_EmissiveIntensity", 0f);
            if (texture != null) Plugin.Log.LogInfo($"Adjust: mirror picture on {(source != null ? $"a copy of '{source.name}'" : "the plain shader")}, its glow off");
            return made;
        }

        private static void Opaque(Material material)
        {
            void Set(string name, float value) { if (material.HasProperty(name)) material.SetFloat(name, value); }
            Set("_SurfaceType", 0f);
            Set("_BlendMode", 0f);
            Set("_SrcBlend", 1f);
            Set("_DstBlend", 0f);
            Set("_AlphaSrcBlend", 1f);
            Set("_AlphaDstBlend", 0f);
            Set("_ZWrite", 1f);
            Set("_TransparentZWrite", 1f);
            Set("_AlphaCutoffEnable", 0f);
            Set("_EnableFogOnTransparent", 0f);
            Set("_CullMode", 2f);
            Set("_CullModeForward", 2f);
            Set("_ZTestDepthEqualForOpaque", 4f);
            material.SetOverrideTag("RenderType", "Opaque");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
        }

        public static void Update()
        {
            if (camera == null || surface == null) return;
            var vr = VrCamera.Instance;
            var head = vr != null && vr.Camera != null ? vr.Camera.transform : null;
            if (head == null) return;
            var width = Width * size;
            var height = Height * size;
            var centre = surface.position;
            var normal = -surface.forward;    // to the player
            var right = surface.right;
            var up = surface.up;
            var eye = head.position;
            var ahead = Vector3.Dot(eye - centre, normal);
            camera.enabled = ahead > 0.05f * size;
            if (!camera.enabled) return;
            var mirrored = eye - 2f * ahead * normal;
            // behind the mirror, looking through it: its right is the mirror's left
            camera.transform.SetPositionAndRotation(mirrored, Quaternion.LookRotation(normal, up));
            var camRight = -right;
            var toCentre = centre - mirrored;
            var near = ahead;
            var l = Vector3.Dot(toCentre, camRight) - width / 2f;
            var r = l + width;
            var b = Vector3.Dot(toCentre, up) - height / 2f;
            var t = b + height;
            const float far = 500f;
            camera.nearClipPlane = near;
            camera.farClipPlane = far;
            // The pass layer besides: there the helmet is, which the player's own view leaves out.
            camera.cullingMask = vr.Camera.cullingMask | 1 << VrUi.PassLayer;
            var worn = VrSuitLocal.MirrorHelmet(true);
            if (worn != helmetShown)
            {
                helmetShown = worn;
                Plugin.Log.LogInfo($"Adjust: the helmet {(worn ? "shows in the mirror" : "is not in the mirror (no suit's helmet)")}");
            }
            var p = new Matrix4x4();
            p[0, 0] = 2f * near / (r - l);
            p[0, 2] = (r + l) / (r - l);
            p[1, 1] = 2f * near / (t - b);
            p[1, 2] = (t + b) / (t - b);
            p[2, 2] = -(far + near) / (far - near);
            p[2, 3] = -2f * far * near / (far - near);
            p[3, 2] = -1f;
            camera.projectionMatrix = p;
        }

        public static void Remove()
        {
            VrSuitLocal.MirrorHelmet(false);
            helmetShown = false;
            if (camera != null) camera.targetTexture = null;
            if (placed != null) Object.Destroy(placed);
            if (picture != null)
            {
                picture.Release();
                Object.Destroy(picture);
            }
            if (look != null) Object.Destroy(look);
            placed = null;
            surface = null;
            camera = null;
            picture = null;
            look = null;
        }
    }
}
