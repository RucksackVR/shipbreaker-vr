using System;
using System.IO;
using System.Text;
using BepInEx;
using UnityEngine;
using UnityEngine.XR;

namespace ShipbreakerVR
{
    // The controller test log (Raik, 2026-12-27, for players with Valve Index, Steam Frame or PSVR2 controllers, which he
    // cannot test himself): while Experimente/ControllerTestprotokoll is on, what the controllers tell is written to a
    // text file in the game's folder (BepInEx\ShipbreakerVR-Controllertest), one file a session: the runtime, each hand's
    // device and interaction profile, then every change of the grip's wrap and force, the trigger, the buttons, the stick
    // and the trackpad, at most LinesPerSecond lines a hand, and each grab and let go with the values it came at. Nothing
    // is sent anywhere; the player sends the file if they like. Off by default; stops by itself at MostBytes.
    internal static class VrControllerTestLog
    {
        static VrControllerTestLog() => VrSession.OnUnload("controller test log", Stop);

        private const float LinesPerSecond = 20f;
        private const long MostBytes = 20L * 1024 * 1024;
        // Changes smaller than this (of a 0..1 value) are not written.
        private const float Step = 0.03f;

        private static StreamWriter writer;
        private static string path;
        private static long written;
        private static float started;
        private static readonly State[] Last = { new State(), new State() };
        private static readonly float[] WrittenAt = { -1f, -1f };
        private static readonly string[] Profiles = { "", "" };
        private static float flushAt;

        private sealed class State
        {
            public float Wrap = -1f, Force = -1f, Trigger = -1f;
            public Vector2 Stick, Pad;
            public bool Grip, Primary, Secondary, StickClick, Menu, Valid;
        }

        public static string Folder => Path.Combine(Paths.BepInExRootPath, "ShipbreakerVR-Controllertest");

        // From VrFrame after VrInput.Update.
        public static void Update()
        {
            var on = VrSettings.ControllerTestLog != null && VrSettings.ControllerTestLog.Value && VrXr.IsRunning;
            if (!on)
            {
                Close("switched off");
                return;
            }
            if (writer == null && !Open()) return;
            try
            {
                Hand(VrInput.Left, 0);
                Hand(VrInput.Right, 1);
                if (Time.unscaledTime > flushAt)
                {
                    writer.Flush();
                    flushAt = Time.unscaledTime + 1f;
                }
                if (written > MostBytes) Close($"full at {MostBytes / (1024 * 1024)} MB");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Controller test log: writing failed, stopped ({e.GetType().Name}: {e.Message})");
                Close(null);
                VrSettings.ControllerTestLog.Value = false;
            }
        }

        private static bool Open()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                path = Path.Combine(Folder, DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
                writer = new StreamWriter(path, false, new UTF8Encoding(false));
                written = 0;
                started = Time.unscaledTime;
                for (var i = 0; i < 2; i++)
                {
                    Last[i] = new State();
                    WrittenAt[i] = -1f;
                    Profiles[i] = "";
                }
                Write($"ShipbreakerVR {Plugin.Version} controller test log, {DateTime.Now:yyyy-MM-dd HH:mm}. Written only to this file, nothing is sent anywhere.");
                Write($"Runtime: '{VrControllerInfo.SystemName}'. Own controller profiles {(VrSettings.OwnProfiles?.Value ?? false ? "on" : "off")}, grip force to hold {VrSettings.IndexGripForce?.Value ?? 0.25f:0.00}.");
                Write("Columns: seconds, hand, wrap (grip value), force (Index), trigger, grip held, buttons (A/X, B/Y, stick click, menu), stick x/y, trackpad x/y.");
                Plugin.Log.LogInfo($"Controller test log: writing to {path}");
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Controller test log: cannot write to {Folder} ({e.GetType().Name}: {e.Message}), switched off");
                writer = null;
                VrSettings.ControllerTestLog.Value = false;
                return false;
            }
        }

        private static void Close(string why)
        {
            if (writer == null) return;
            try
            {
                if (why != null) Write($"Log ends: {why}.");
                writer.Dispose();
            }
            catch (Exception)
            {
            }
            writer = null;
            if (why != null) Plugin.Log.LogInfo($"Controller test log: {path} closed, {why}");
        }

        private static void Write(string line)
        {
            writer.WriteLine(line);
            written += line.Length + 2;
        }

        private static void Hand(VrInput.Hand hand, int i)
        {
            var last = Last[i];
            var t = Time.unscaledTime - started;
            if (hand.Valid != last.Valid)
            {
                last.Valid = hand.Valid;
                Write($"{t:0.00} {hand.Name}: controller {(hand.Valid ? $"'{hand.Device.name}' ({hand.Device.manufacturer})" : "gone")}");
            }
            if (!hand.Valid) return;
            var profile = VrControllerInfo.ProfileOf(hand.Name);
            if (profile != Profiles[i])
            {
                Profiles[i] = profile;
                Write($"{t:0.00} {hand.Name}: interaction profile {profile}");
            }
            hand.Device.TryGetFeatureValue(CommonUsages.secondary2DAxis, out var pad);
            hand.Device.TryGetFeatureValue(CommonUsages.menuButton, out var menu);
            if (hand.Grip.Pressed || hand.Grip.Released)
                Write($"{t:0.00} {hand.Name}: grip {(hand.Grip.Pressed ? "HOLDS" : "LETS GO")} at wrap {hand.GripValue:0.00}, force {(hand.ForceSensed ? hand.GripForce.ToString("0.00") : "none")}");
            var changed = Mathf.Abs(hand.GripValue - last.Wrap) >= Step || Mathf.Abs(hand.GripForce - last.Force) >= Step
                || Mathf.Abs(hand.TriggerValue - last.Trigger) >= Step || (hand.Stick - last.Stick).magnitude >= Step
                || (pad - last.Pad).magnitude >= Step || hand.Grip.Down != last.Grip || hand.Primary.Down != last.Primary
                || hand.Secondary.Down != last.Secondary || hand.StickClick.Down != last.StickClick || menu != last.Menu;
            if (!changed || Time.unscaledTime - WrittenAt[i] < 1f / LinesPerSecond) return;
            WrittenAt[i] = Time.unscaledTime;
            last.Wrap = hand.GripValue;
            last.Force = hand.GripForce;
            last.Trigger = hand.TriggerValue;
            last.Stick = hand.Stick;
            last.Pad = pad;
            last.Grip = hand.Grip.Down;
            last.Primary = hand.Primary.Down;
            last.Secondary = hand.Secondary.Down;
            last.StickClick = hand.StickClick.Down;
            last.Menu = menu;
            Write($"{t:0.00} {hand.Name} {hand.GripValue:0.00} {(hand.ForceSensed ? hand.GripForce.ToString("0.00") : "-")} {hand.TriggerValue:0.00} {(hand.Grip.Down ? "held" : "free")} "
                + $"{(hand.Primary.Down ? 1 : 0)}{(hand.Secondary.Down ? 1 : 0)}{(hand.StickClick.Down ? 1 : 0)}{(menu ? 1 : 0)} {hand.Stick.x:0.00}/{hand.Stick.y:0.00} {pad.x:0.00}/{pad.y:0.00}");
        }

        public static void Stop() => Close("the game ends");
    }
}
