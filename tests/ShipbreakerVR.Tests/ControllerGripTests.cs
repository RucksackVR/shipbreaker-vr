using Xunit;

namespace ShipbreakerVR.Tests
{
    // The Valve Index's grip (VrInput.IndexHolds): it holds by the squeeze, not by the fingers lying on the handle.
    public class ControllerGripTests
    {
        private const float HoldAt = 0.25f;

        [Fact]
        public void AHandOnlyLyingOnTheGripDoesNotHold()
        {
            Assert.False(VrInput.IndexHolds(1f, 0f, false, HoldAt));
            Assert.False(VrInput.IndexHolds(0.8f, 0f, false, HoldAt));
        }

        [Fact]
        public void ASqueezeAsHardAsSetHolds()
        {
            Assert.False(VrInput.IndexHolds(1f, 0.2f, false, HoldAt));
            Assert.True(VrInput.IndexHolds(1f, 0.25f, false, HoldAt));
            Assert.True(VrInput.IndexHolds(1f, 0.6f, false, HoldAt));
        }

        // Once held, a loosened squeeze still holds; it lets go below 0.05 or with the fingers opening.
        [Fact]
        public void HeldItLetsGoOnlyWhenTheSqueezeIsAlmostGone()
        {
            Assert.True(VrInput.IndexHolds(1f, 0.1f, true, HoldAt));
            Assert.True(VrInput.IndexHolds(1f, 0.06f, true, HoldAt));
            Assert.False(VrInput.IndexHolds(1f, 0.04f, true, HoldAt));
            Assert.False(VrInput.IndexHolds(0.6f, 0f, true, HoldAt));
        }

        // A light setting lets go at half of it, so taking hold and letting go never meet.
        [Fact]
        public void ALightSettingLetsGoBelowHalfOfIt()
        {
            Assert.True(VrInput.IndexHolds(1f, 0.05f, false, 0.05f));
            Assert.True(VrInput.IndexHolds(1f, 0.03f, true, 0.05f));
            Assert.False(VrInput.IndexHolds(1f, 0.02f, true, 0.05f));
        }
    }
}
