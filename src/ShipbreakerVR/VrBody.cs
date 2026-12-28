using System.Collections.Generic;
using System.Reflection;
using BBI;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipbreakerVR
{
    // Makes the body follow the head. The game rotates the body in OrientationController.HandleAxisRotation via
    // Rigidbody.MoveRotation(rotation * mouse rotation). We intercept that call: the mouse rotation turns the playspace,
    // and the body is set to playspace * head. If something else rotates the body (death, respawn), we adopt its orientation.
    internal static class VrBody
    {
        private const float ReorientSpeed = 2f;

        // Rotation of the game camera relative to the body, measured at sync.
        private static Quaternion cameraOffset = Quaternion.identity;
        private static bool synced;
        private static bool offsetLogged;
        private static bool levelNext;

        // Targets set in the last two seconds; MoveRotation only applies on the next physics step, so the body is at one of
        // these. Two seconds, not eight calls (until 0.35.0): holding a heavy part with the grapple the physics left the
        // body where it was for several calls (log 2026-12-08, 'Body stall:'), the last target it sat on dropped out of
        // eight, and the body counted as turned by something else: the view took it over and jumped 20 to 30 degrees.
        private static readonly BodyTargets recent = new BodyTargets();

        public static void Resync() => synced = false;

        // The playspace set by the mod (VrAdjust's way to its platform and back): the body follows it, however it stands
        // now; it is not taken for turned by something else.
        public static void Place(Quaternion playspace)
        {
            if (VrCamera.Instance == null) return;
            VrCamera.Instance.Playspace = playspace;
            placed = true;
        }

        private static bool placed;

        // The game starts a shift looking up at the ship, which feels off with a real neck: the shift starts level instead,
        // in the same heading.
        public static void LevelNext() => levelNext = true;

        public static void MoveRotation(Rigidbody body, Quaternion gameTarget)
        {
            var vr = VrCamera.Instance;
            if (vr == null || !vr.BodyFollowsHead)
            {
                // Without VR the game turns the body as usual.
                synced = false;
                // Turns from the motion controllers act on the body directly; the camera follows it.
                body.MoveRotation(vr != null ? VrClimb.TakeSpin(Time.deltaTime) * VrControls.TakeTurn() * gameTarget : gameTarget);
                return;
            }

            // Held on the fitting's platform (VrAdjust): the body is kinematic there and does not take MoveRotation, so after two seconds
            // it counted as turned by something else and the view jumped back to it (Raik, 2026-12-27; up to 65 degrees in
            // the log). There the view leads: always level, the right stick turns it around the world's up, the head is
            // free, and the body is turned at once.
            if (VrAdjust.On)
            {
                VrClimb.TakeSpin(Time.deltaTime);
                vr.Playspace = VrCamera.Yaw(VrControls.TakeTurn() * vr.Playspace);
                body.rotation = vr.Playspace * vr.HeadRotation * Quaternion.Inverse(cameraOffset);
                return;
            }

            // A level start asked for while the shift was still loading: synced again once its gameplay runs, so it applies.
            if (levelNext && synced && GameSession.CurrentGameState == GameSession.GameState.Gameplay) synced = false;

            var current = body.rotation;
            var mouse = Quaternion.Inverse(current) * gameTarget;
            var head = vr.HeadRotation;
            if (placed)
            {
                placed = false;
                recent.Clear();
                recent.Add(current, Time.time);
            }

            if (!synced || !IsRecent(current))
            {
                var cam = LynxCameraController.MainCameraTransform;
                if (!synced && cam != null) cameraOffset = Quaternion.Inverse(body.transform.rotation) * cam.rotation;
                if (!offsetLogged)
                {
                    offsetLogged = true;
                    Plugin.Log.LogInfo($"Body follows head. Camera relative to body: {cameraOffset.eulerAngles}");
                }
                // Place the playspace so the view stays exactly where the game camera is looking.
                vr.Playspace = current * cameraOffset * Quaternion.Inverse(head);
                if (levelNext && GameSession.CurrentGameState == GameSession.GameState.Gameplay)
                {
                    levelNext = false;
                    var ahead = (current * cameraOffset) * Vector3.forward;
                    var look = head * Vector3.forward;
                    ahead.y = 0f;
                    look.y = 0f;
                    if (ahead.sqrMagnitude > 1e-6f && look.sqrMagnitude > 1e-6f)
                        vr.Playspace = Quaternion.LookRotation(ahead, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(look, Vector3.up));
                    Plugin.Log.LogInfo("Body: the shift starts level");
                }
                recent.Clear();
                recent.Add(current, Time.time);
                synced = true;
            }

            // Head expressed as a body rotation; the mouse rotation acts around the body's axes.
            var headAsBody = head * Quaternion.Inverse(cameraOffset);
            var playspace = vr.Playspace * headAsBody * mouse * Quaternion.Inverse(headAsBody);
            // Roll and turns from the motion controllers act in world space.
            playspace = VrClimb.TakeSpin(Time.deltaTime) * VrControls.TakeTurn() * playspace;

            // In VR, "Reorient" levels the playspace instead of the body.
            if (LynxControls.Instance != null && LynxControls.Instance.GetInputIsPressed(GameplayActions.GameplayActionSet.Reorient))
            {
                var forward = playspace * Vector3.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude > 1e-6f)
                    playspace = Quaternion.Slerp(playspace, Quaternion.LookRotation(forward.normalized, Vector3.up), ReorientSpeed * Time.deltaTime);
            }

            // Stabilized: whatever tipped it, it comes back level with the horizon.
            // Not while it swings round a hand (climbing as Hachimaki): that is the turn asked for.
            // Held by the magnetic boots the body stands up to the surface instead (VrMagBoots).
            if (!VrClimb.Swings && !VrMagBoots.Attached) playspace = VrFlightComfort.Level(playspace, Time.deltaTime);
            playspace = VrMagBoots.Align(playspace, Time.deltaTime);

            vr.Playspace = playspace;
            var target = playspace * headAsBody;
            recent.Add(target, Time.time);
            body.MoveRotation(target);
        }

        private static bool IsRecent(Quaternion rotation) => recent.Has(rotation, Time.time);
    }

    // The body's targets VrBody set, each with its time; a rotation is one of them if it was set within KeepFor.
    internal class BodyTargets
    {
        public const float KeepFor = 2f;
        // Room for two seconds at up to 256 calls a second; older ones are overwritten first.
        private const int Room = 512;
        private readonly Quaternion[] rotations = new Quaternion[Room];
        private readonly float[] times = new float[Room];
        private int next, count;

        public void Clear()
        {
            next = 0;
            count = 0;
        }

        public void Add(Quaternion rotation, float time)
        {
            rotations[next] = rotation;
            times[next] = time;
            next = (next + 1) % Room;
            if (count < Room) count++;
        }

        // The target set last (identity before any).
        public Quaternion Newest => count == 0 ? Quaternion.identity : rotations[(next - 1 + Room) % Room];

        // The targets set within KeepFor, newest first (for the local body trace).
        public IEnumerable<Quaternion> Within(float now)
        {
            for (var i = 1; i <= count; i++)
            {
                var at = (next - i + Room) % Room;
                if (now - times[at] > KeepFor) yield break;
                yield return rotations[at];
            }
        }

        public bool Has(Quaternion rotation, float now)
        {
            // Newest first: the body is nearly always at one of the last few.
            for (var i = 1; i <= count; i++)
            {
                var at = (next - i + Room) % Room;
                if (now - times[at] > KeepFor) return false;
                if (Mathf.Abs(Quaternion.Dot(rotations[at], rotation)) > 0.999999f) return true;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(OrientationController), "HandleAxisRotation")]
    internal static class OrientationControllerAxisRotationPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var moveRotation = AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.MoveRotation));
            var replacement = AccessTools.Method(typeof(VrBody), nameof(VrBody.MoveRotation));
            var replaced = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(moveRotation))
                {
                    instruction.opcode = System.Reflection.Emit.OpCodes.Call;
                    instruction.operand = replacement;
                    replaced++;
                }
                yield return instruction;
            }
            PatchReport.Count("Body rotation", original, replaced, "rotation call(s)");
        }
    }

    // On "Reorient" the game aligns the body directly; in VR, VrBody handles it via the playspace.
    [HarmonyPatch(typeof(OrientationController), "HandleReorient")]
    internal static class OrientationControllerReorientPatch
    {
        private static bool Prefix() => VrCamera.Instance == null || !VrCamera.Instance.BodyFollowsHead;
    }
}
