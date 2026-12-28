using BBI.Unity.Game;
using Xunit;
using Use = ShipbreakerVR.VrButtonHints.Use;

namespace ShipbreakerVR.Tests
{
    // The button hints on the hand (VrButtonHints): which words a tool's state asks for and when they show briefly.
    public class ButtonHintsTests
    {
        [Fact]
        public void TheGrapplesHintsFollowItsState()
        {
            const EquipmentController.Equipment grapple = EquipmentController.Equipment.GrappleHook;
            Assert.Equal(Use.Grapple, VrButtonHints.UseOf(grapple, false, false, false, false));
            // A trigger pulled at nothing hooks nothing; a rope still there with the trigger let go neither.
            Assert.Equal(Use.Grapple, VrButtonHints.UseOf(grapple, false, true, false, false));
            Assert.Equal(Use.Grapple, VrButtonHints.UseOf(grapple, false, false, true, false));
            Assert.Equal(Use.Hooked, VrButtonHints.UseOf(grapple, false, true, true, false));
            Assert.Equal(Use.Tethers, VrButtonHints.UseOf(grapple, true, false, false, false));
            Assert.Equal(Use.Placing, VrButtonHints.UseOf(grapple, true, true, false, false));
        }

        [Fact]
        public void TheCutterHasItsTwoModesAndTheChargesNone()
        {
            Assert.Equal(Use.Splitsaw, VrButtonHints.UseOf(EquipmentController.Equipment.CuttingTool, false, true, false, false));
            Assert.Equal(Use.Stinger, VrButtonHints.UseOf(EquipmentController.Equipment.CuttingTool, false, false, false, true));
            Assert.Equal(Use.None, VrButtonHints.UseOf(EquipmentController.Equipment.DemoCharge, false, false, false, false));
            Assert.Equal(Use.None, VrButtonHints.UseOf(EquipmentController.Equipment.None, false, false, false, false));
        }

        [Fact]
        public void TakingAToolAndChangingItsModeStartTheShortShowing()
        {
            Assert.True(VrButtonHints.Starts(Use.None, Use.Grapple, 99));
            Assert.True(VrButtonHints.Starts(Use.Grapple, Use.Tethers, 99));
            Assert.True(VrButtonHints.Starts(Use.Splitsaw, Use.Stinger, 99));
            Assert.False(VrButtonHints.Starts(Use.Grapple, Use.Grapple, 0));
            Assert.False(VrButtonHints.Starts(Use.Grapple, Use.None, 0));
        }

        [Fact]
        public void AHookedPartStartsItOnlyTheFirstTimesAndLettingGoNever()
        {
            Assert.True(VrButtonHints.Starts(Use.Grapple, Use.Hooked, 0));
            Assert.False(VrButtonHints.Starts(Use.Grapple, Use.Hooked, VrButtonHints.Lessons));
            Assert.False(VrButtonHints.Starts(Use.Hooked, Use.Grapple, 0));
            Assert.False(VrButtonHints.Starts(Use.Placing, Use.Tethers, 0));
        }

        [Fact]
        public void AnArmStretchedOutFadesThem()
        {
            Assert.Equal(1f, VrButtonHints.Near(0.45f));
            Assert.InRange(VrButtonHints.Near(0.65f), 0.4f, 0.6f);
            Assert.Equal(0f, VrButtonHints.Near(0.8f));
        }
    }
}
