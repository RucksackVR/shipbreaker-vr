using ShipbreakerVR;
using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    // The helmet lamp's cone and the base light inside ships (VrShipLight).
    public class ShipLightTests
    {
        [Fact]
        public void TheLampIsAFewDegreesNarrower()
        {
            Assert.Equal(52f, ShipLight.Narrowed(60f, 8f), 3);
        }

        [Fact]
        public void ANarrowLampKeepsTwoThirdsOfItsCone()
        {
            Assert.Equal(10f, ShipLight.Narrowed(15f, 8f), 3);
        }

        [Fact]
        public void TheBaseLightGoesToTheSettingsShare()
        {
            Assert.Equal(0.6f, ShipLight.Dimmed(1f, 60f, 1f), 3);
            Assert.Equal(1.2f, ShipLight.Dimmed(2f, 60f, 1f), 3);
            Assert.Equal(1f, ShipLight.Dimmed(1f, 100f, 1f), 3);
        }

        [Fact]
        public void ReflectionsGoOnlyPartOfTheWay()
        {
            Assert.Equal(0.8f, ShipLight.Dimmed(1f, 60f, 0.5f), 3);
        }
    
        // The lamp shines from the side of the head it is switched on: the left, the right for the left-handed.
        [Fact]
        public void TheLampSitsOnItsSwitchsSide()
        {
            var right = new Vector3(0.11f, 0.05f, 0.09f);
            var moved = ShipLight.ToSwitchSide(right, 0.08f, false);
            Assert.Equal(-0.11f, moved.x, 4);
            Assert.Equal(0.05f, moved.y, 4);
            Assert.Equal(0.09f, moved.z, 4);
            // Already there, it stays; in the middle it goes out a little.
            Assert.Equal(-0.11f, ShipLight.ToSwitchSide(new Vector3(-0.11f, 0f, 0f), 0.08f, false).x, 4);
            Assert.Equal(-0.08f, ShipLight.ToSwitchSide(Vector3.zero, 0.08f, false).x, 4);
            Assert.Equal(0.11f, ShipLight.ToSwitchSide(right, 0.08f, true).x, 4);
            // Turned 10 degrees to the left, mirrored it points 10 to the right; not flipped, as it was.
            // (Quaternions by hand: Unity's own AngleAxis is native code and not there in the tests.)
            var inward = new Quaternion(0f, Mathf.Sin(-5f * Mathf.Deg2Rad), 0f, Mathf.Cos(-5f * Mathf.Deg2Rad));
            var mirrored = ShipLight.Mirrored(inward, true) * Vector3.forward;
            Assert.True(mirrored.x > 0.1f);
            Assert.Equal((inward * Vector3.forward).x, (ShipLight.Mirrored(inward, false) * Vector3.forward).x, 4);
            // Its pitch stays.
            var down = new Quaternion(Mathf.Sin(7.5f * Mathf.Deg2Rad), 0f, 0f, Mathf.Cos(7.5f * Mathf.Deg2Rad));
            Assert.Equal((down * Vector3.forward).y, (ShipLight.Mirrored(down, true) * Vector3.forward).y, 4);
        }
    }
}
