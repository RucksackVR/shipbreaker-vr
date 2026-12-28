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

        // Before the first squeeze of a session too a hand lying on the handle does not hold.
        [Fact]
        public void TheForceCountsFromTheStart()
        {
            var sensor = new VrInput.ForceSensor();
            for (var t = 0f; t < 60f; t += 0.1f) Assert.True(sensor.Counts(1f, 0f, t));
        }

        // A hand opened and laid on again now and then is no sign of a dead sensor.
        [Fact]
        public void TheHandLaidOnNowAndThenChangesNothing()
        {
            var sensor = new VrInput.ForceSensor();
            for (var i = 0; i < 20; i++)
            {
                Assert.True(sensor.Counts(0f, 0f, i * 5f));
                Assert.True(sensor.Counts(1f, 0f, i * 5f + 1f));
            }
        }

        // Closed five times in a row without any force: the sensor is dead, the wrap counts, until it tells a force.
        [Fact]
        public void ADeadSensorGivesWayToTheWrap()
        {
            var sensor = new VrInput.ForceSensor();
            for (var i = 0; i < 5; i++)
            {
                Assert.True(sensor.Counts(0f, 0f, i));
                Assert.Equal(i < 4, sensor.Counts(1f, 0f, i + 0.5f));
            }
            Assert.False(sensor.Counts(1f, 0f, 30f));
            Assert.True(sensor.Counts(1f, 0.1f, 31f));
            for (var i = 0; i < 9; i++)
            {
                Assert.True(sensor.Counts(0f, 0f, 32f + i));
                Assert.True(sensor.Counts(1f, 0f, 32.5f + i));
            }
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
