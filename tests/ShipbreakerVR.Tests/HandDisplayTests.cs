using ShipbreakerVR;
using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    // The hand display (VrHandDisplay): when its symbol shows, and touches on its window.
    public class HandDisplayTests
    {
        private static readonly Vector3 Palm = new Vector3(0f, -0.3f, 0.4f);

        [Fact]
        public void ThePalmTurnedToTheEyesShowsTheSymbol()
        {
            var eye = Vector3.zero;
            var toEye = (eye - Palm).normalized;
            Assert.True(VrHandDisplay.Facing(Palm, toEye, eye, Palm - eye));
        }

        [Fact]
        public void ThePalmTurnedAwayDoesNot()
        {
            var eye = Vector3.zero;
            Assert.False(VrHandDisplay.Facing(Palm, (Palm - eye).normalized, eye, Palm - eye));
        }

        [Fact]
        public void APalmNotLookedAtDoesNot()
        {
            var eye = Vector3.zero;
            Assert.False(VrHandDisplay.Facing(Palm, (eye - Palm).normalized, eye, Vector3.forward * -1f));
        }

        [Fact]
        public void AnArrowIsPressedOnceUntilTheTipLeavesIt()
        {
            var arrow = new Rect(0f, 0f, 26f, 17f);
            var armed = true;
            Assert.False(VrHandDisplay.Presses(new Vector3(10f, 8f, -30f), arrow, ref armed));
            Assert.True(VrHandDisplay.Presses(new Vector3(10f, 8f, -2f), arrow, ref armed));
            Assert.False(VrHandDisplay.Presses(new Vector3(10f, 8f, 1f), arrow, ref armed));
            Assert.False(VrHandDisplay.Presses(new Vector3(10f, 8f, -12f), arrow, ref armed));
            Assert.False(VrHandDisplay.Presses(new Vector3(10f, 8f, -25f), arrow, ref armed));
            Assert.True(VrHandDisplay.Presses(new Vector3(10f, 8f, -3f), arrow, ref armed));
        }

        [Fact]
        public void BesideAnArrowNothingIsPressed()
        {
            var armed = true;
            Assert.False(VrHandDisplay.Presses(new Vector3(40f, 8f, 0f), new Rect(0f, 0f, 26f, 17f), ref armed));
            Assert.True(armed);
        }

        [Fact]
        public void TheWindowGrowsWithItsRows()
        {
            Assert.True(VrHandDisplay.HeightFor(15) > VrHandDisplay.HeightFor(10));
            Assert.InRange(VrHandDisplay.HeightFor(15), 300f, 420f);
        }
    }
}
