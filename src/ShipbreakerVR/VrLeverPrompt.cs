using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipbreakerVR
{
    // No prompt for a lever turned by hand (VrLever): the game shows what to press for the interactable offered, and A
    // does not use such a lever (Raik). The prompt's group is made invisible after the game's own Update, and the game's
    // own value is put back before its next one, so the game fades it as before and any other prompt shows as it would.
    // Only while the hands can work it: with holding on switched off (Steuerung/Festhalten) or the tools not aimed with
    // the hand, no hand takes hold of a lever, the game offers it from the view and A uses it, so its prompt shows
    // again (Raik, 2026-11-23: where an option switches the hand's way off and the button does it, the prompt is back).
    // Experimente/HebelNamen (Raik, 2026-12-09, release 0.35.0, to look at): of a lever or button worked by hand only
    // the name shows; the button's pictures, the hold's circle and the action's, description's and value's texts are
    // switched off after the game's Update and back on before its next one, as the group's alpha is.
    [HarmonyPatch(typeof(InteractionUIController), "Update")]
    internal static class VrLeverPrompt
    {
        private static readonly AccessTools.FieldRef<InteractionUIController, InteractableObject> Current =
            AccessTools.FieldRefAccess<InteractionUIController, InteractableObject>("mCurrentInteractable");
        private static readonly AccessTools.FieldRef<InteractionUIController, CanvasGroup> Group =
            AccessTools.FieldRefAccess<InteractionUIController, CanvasGroup>("m_InteractionGroup");

        private static readonly string[] NotForHands =
        {
            "m_ActionLabel", "m_DescriptionLabel", "m_ValueLabel", "m_ButtonSprite", "m_PressedSprite", "m_RadialProgress", "m_CompleteSprite",
        };
        private static readonly System.Reflection.FieldInfo[] NotForHandsFields =
            System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Where(System.Linq.Enumerable.Select(NotForHands, name => AccessTools.Field(typeof(InteractionUIController), name)), field => field != null));
        // The parts switched off for the name alone, to switch on again.
        private static readonly System.Collections.Generic.List<Behaviour> offForName = new System.Collections.Generic.List<Behaviour>();

        private static CanvasGroup hidden;
        private static float gameAlpha;
        private static int logs;

        static VrLeverPrompt() => VrSession.OnUnload("lever prompt", Release);

        // A prompt hidden when the mod is unloaded shows again: the prefix that puts it back is gone then.
        private static void Release()
        {
            if (hidden != null) hidden.alpha = gameAlpha;
            hidden = null;
            ShowAll();
        }

        private static void ShowAll()
        {
            foreach (var part in offForName)
                if (part != null) part.enabled = true;
            offForName.Clear();
        }

        // That group's alpha as the game has it, also while it is hidden here (VrStowPrompt keeps it to put it back).
        internal static float GameAlpha(CanvasGroup group) => group != null && group == hidden ? gameAlpha : group != null ? group.alpha : 1f;

        // Every lever and button is worked by hand now (Raik): their prompts go, and the game's own grab is left out for
        // them (VrInteractGrab). Things to collect and breakers to remove keep both.
        public static bool WorkedByHand(InteractableObject control)
        {
            if (control == null || VrKiosk.UsedFromView(control)) return false;
            if (VrLever.Turnable(control) || VrNacelle.Is(control)) return true;
            var type = VrLever.TypeName(control);
            return type.StartsWith("Lever") || type.StartsWith("PushButton");
        }

        // What a hand holds to pull at, where the prompt's button does nothing meanwhile (VrToolInput leaves the
        // interaction out): a demo charge on a wall, which the hand pulls off (VrChargeDisarm), and a device stripped
        // for its part (VrPullOff). Their prompts named a button that did nothing (Raik, 2026-11-23: hide them).
        private static bool PulledByHand(InteractableObject control)
        {
            if (control == null) return false;
            if (VrPullOff.Extracting && VrPullOff.Extractable(control)) return true;
            // A thing on a piece cut loose from the ship: pulled off by hand (Raik, 2026-12-06: its prompt showed).
            if (VrPullOff.OnPiece(control) && VrPullOff.Usable(control)) return true;
            return VrChargeDisarm.Holds && VrLever.TypeName(control).StartsWith("DemoCharge_Disarm");
        }

        private static void Prefix()
        {
            if (hidden != null) hidden.alpha = gameAlpha;
            hidden = null;
            ShowAll();
        }

        private static void Postfix(InteractionUIController __instance)
        {
            if (!VrXr.IsRunning || !VrAim.Active || VrSettings.Climbing == null || !VrSettings.Climbing.Value) return;
            var control = Current(__instance);
            if (!WorkedByHand(control) && !PulledByHand(control)) return;
            if (!PulledByHand(control) && VrSettings.LeverNames != null && VrSettings.LeverNames.Value)
            {
                foreach (var field in NotForHandsFields)
                {
                    if (!(field.GetValue(__instance) is Behaviour part) || !part.enabled) continue;
                    part.enabled = false;
                    offForName.Add(part);
                }
                if (logs++ < 8) Plugin.Log.LogInfo($"Lever: only the name shown for '{control.name}' ({VrLever.TypeName(control)}), it is worked by hand");
                return;
            }
            var group = Group(__instance);
            if (group == null) return;
            gameAlpha = group.alpha;
            group.alpha = 0f;
            hidden = group;
            if (logs++ < 8) Plugin.Log.LogInfo($"Lever: no prompt for '{control.name}' ({VrLever.TypeName(control)}), it is worked by hand");
        }
    }
}
