using UnityEngine;
using BBI.Unity.Game;
using Xunit;
using Equipment = BBI.Unity.Game.EquipmentController.Equipment;

namespace ShipbreakerVR.Tests
{
    public class HandTests
    {
        private static readonly VrHand Left = VrHand.Left;
        private static readonly VrHand Right = VrHand.Right;

        // Both hands empty, the right one the tool hand, the tools aiming with the hand.
        public HandTests()
        {
            SettingsTests.Bind();
            VrHand.StopHolding(Left);
            VrHand.StopHolding(Right);
            VrHand.DropSecond();
            VrHand.Unhide();
            VrHand.ResetGameTool();
            VrHand.Apply(true, Equipment.None);
        }

        // The empty hand's fist follows the grip's travel (0.33.0).
        [Theory]
        [InlineData(0f, 0f)]
        [InlineData(0.03f, 0f)]
        [InlineData(0.465f, 0.5f)]
        [InlineData(0.9f, 1f)]
        [InlineData(1f, 1f)]
        public void TheGripClosesTheHandAsFarAsItIsPressed(float grip, float closed) =>
            Assert.Equal(closed, VrInput.Squeezed(grip), 3);

        [Fact]
        public void GameToolGoesIntoTheToolHand()
        {
            VrHand.Apply(true, Equipment.CuttingTool);
            Assert.Equal(HandState.GameTool, Right.State);
            Assert.Equal(Equipment.CuttingTool, Right.Tool);
            Assert.Equal(HandState.Empty, Left.State);
        }

        [Fact]
        public void WithoutAimingBothHandsAreEmpty()
        {
            VrHand.Apply(false, Equipment.CuttingTool);
            Assert.Equal(HandState.Empty, Right.State);
            Assert.Equal(HandState.Empty, Left.State);
        }

        // The second tool is kept while the tools do not aim with the hand, and comes back with it.
        [Fact]
        public void WithoutAimingTheSecondToolRests()
        {
            VrHand.KeepSecond(Left, Equipment.GrappleHook);
            VrHand.Apply(false, Equipment.CuttingTool);
            Assert.Equal(HandState.Empty, Left.State);
            Assert.Equal(Equipment.GrappleHook, VrHand.Second);
            VrHand.Apply(true, Equipment.CuttingTool);
            Assert.Equal(HandState.SecondTool, Left.State);
        }

        [Fact]
        public void LeftHandDrawsAndPutsAway()
        {
            VrHand.TakeGameTool(Left, Equipment.GrappleHook);
            Assert.Equal(HandState.GameTool, Left.State);
            Assert.Equal(HandState.Empty, Right.State);
            VrHand.ResetGameTool();
            Assert.Same(Right, VrHand.GameToolHand);
        }

        [Fact]
        public void SecondToolBecomesTheGamesTool()
        {
            VrHand.TakeGameTool(Right, Equipment.CuttingTool);
            VrHand.KeepSecond(Left, Equipment.GrappleHook);
            Assert.Equal(HandState.SecondTool, Left.State);
            Assert.Equal(Equipment.GrappleHook, VrHand.Second);
            Assert.True(Left.HoldsTool);

            VrHand.DropSecond(intoHand: true);
            Assert.Same(Left, VrHand.GameToolHand);
            Assert.Equal(HandState.GameTool, Left.State);
            Assert.Equal(Equipment.GrappleHook, Left.Tool);
            Assert.Equal(HandState.Empty, Right.State);
        }

        [Fact]
        public void HiddenToolComesBack()
        {
            VrHand.Hide(Left, Equipment.GrappleHook);
            Assert.Equal(HandState.HiddenTool, Left.State);
            Assert.False(Left.HoldsTool);
            VrHand.Unhide(intoHand: true);
            Assert.Equal(HandState.GameTool, Left.State);
            Assert.Equal(Equipment.None, VrHand.Hidden);
        }

        [Fact]
        public void OnlyAFreeHandHoldsOn()
        {
            VrHand.Apply(true, Equipment.CuttingTool);
            Assert.False(VrHand.StartHolding(Right));
            Assert.True(VrHand.StartHolding(Left));
            Assert.Equal(HandState.Holding, Left.State);
            Assert.False(Left.HoldsTool);
        }

        [Fact]
        public void BeltZoneKeepsTheHandFromHoldingOn()
        {
            Left.Zone = VrToolBelt.Zone.DemoCharge;
            try
            {
                Assert.False(VrHand.StartHolding(Left));
            }
            finally
            {
                Left.Zone = VrToolBelt.Zone.None;
            }
        }

        [Fact]
        public void TakingAToolLetsGo()
        {
            Assert.True(VrHand.StartHolding(Left));
            VrHand.TakeGameTool(Left, Equipment.GrappleHook);
            Assert.Equal(HandState.GameTool, Left.State);
        }

        // A trigger sensor that tells of the lying finger only in short pulses: after such a pulse the finger counts as
        // off only much later; after a touch held, a lift counts quickly.
        [Fact]
        public void AfterAShortPulseTheIndexFingerStaysInLonger()
        {
            Assert.Equal(1.5f, VrInput.OffAfter(0.05f), 4);
            Assert.Equal(1.5f, VrInput.OffAfter(0.29f), 4);
            Assert.Equal(0.4f, VrInput.OffAfter(0.3f), 4);
            Assert.Equal(0.4f, VrInput.OffAfter(5f), 4);
        }

        // The index finger by the body tracking's joints: straight is no curl, a fist's finger a lot; out only well
        // towards straight of what was seen, and in again sooner than out.
        [Fact]
        public void TheIndexFingerIsOutOnlyWellTowardsStraight()
        {
            var straight = VrBodyTracking.Curl(new Vector3(0, 0, 0), new Vector3(0, 0, 0.07f), new Vector3(0, 0, 0.11f), new Vector3(0, 0, 0.135f), new Vector3(0, 0, 0.155f));
            Assert.InRange(straight, 0f, 0.5f);
            var bent = VrBodyTracking.Curl(new Vector3(0, 0, 0), new Vector3(0, 0, 0.07f), new Vector3(0, -0.04f, 0.07f), new Vector3(0, -0.04f, 0.045f), new Vector3(0, -0.02f, 0.045f));
            Assert.InRange(bent, 269f, 271f);
            // Seen 10 to 110 degrees: out below 40, in again above 60.
            Assert.True(VrBodyTracking.IndexOutBy(30f, 10f, 110f, false));
            Assert.False(VrBodyTracking.IndexOutBy(50f, 10f, 110f, false));
            Assert.True(VrBodyTracking.IndexOutBy(50f, 10f, 110f, true));
            Assert.False(VrBodyTracking.IndexOutBy(70f, 10f, 110f, true));
            // Too little seen to tell: never out by this.
            Assert.False(VrBodyTracking.IndexOutBy(5f, 10f, 20f, false));
        }
    }
}
