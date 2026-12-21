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
    
        // The lamp's brightness by the option: 100 % is the game's, within 20 and 150.
        [Fact]
        public void TheLampsBrightnessIsTheOptionsShareOfTheGames()
        {
            Assert.Equal(1f, ShipLight.LampShare(100f), 3);
            Assert.Equal(0.6f, ShipLight.LampShare(60f), 3);
            Assert.Equal(1.35f, ShipLight.LampShare(135f), 3);
            Assert.Equal(0.2f, ShipLight.LampShare(0f), 3);
            Assert.Equal(1.5f, ShipLight.LampShare(400f), 3);
        }

        // The lamp shines from the side of the head it is switched on: the left, the right for the left-handed.
        [Fact]
        public void TheLampSitsOnItsSwitchsSide()
        {
            var place = new Vector3(0.2f, 0.08f, 0.06f);
            var left = ShipLight.AtSwitch(place, false);
            Assert.Equal(-0.2f, left.x, 4);
            Assert.Equal(0.08f, left.y, 4);
            Assert.Equal(0.06f, left.z, 4);
            Assert.Equal(0.2f, ShipLight.AtSwitch(place, true).x, 4);
        }

        // Level, and turned inwards so that its beam meets the view's middle that far ahead, as the game's own does
        // (56 cm out and 9 behind, 12 degrees inwards: 2.6 m).
        [Fact]
        public void TheLampIsTurnedToMeetTheViewsMiddle()
        {
            Assert.Equal(-11.7f, ShipLight.Inwards(new Vector3(0.556f, 0.273f, -0.09f), 2.6f), 1);
            var from = new Vector3(-0.2f, 0.08f, 0.06f);
            Assert.Equal(4.5f, ShipLight.Inwards(from, 2.6f), 1);
            var way = ShipLight.TowardsView(from, 2.6f) * Vector3.forward;
            Assert.Equal(0f, way.y, 4);
            // Along its way the beam is over the middle 2.6 m ahead of the head.
            var along = (2.6f - from.z) / way.z;
            Assert.Equal(0f, from.x + way.x * along, 3);
        }

        // The helmet's frame and the head's: there and back gives the same, also with the helmet turned and scaled.
        // (Quaternions by hand: Unity's own AngleAxis is native code and not there in the tests.)
        [Fact]
        public void TheHelmetsFrameAndTheHeadsGoThereAndBack()
        {
            var at = new Vector3(0f, 0f, 0.1f);
            var turn = new Quaternion(Mathf.Sin(-0.1f * Mathf.Deg2Rad), 0f, 0f, Mathf.Cos(-0.1f * Mathf.Deg2Rad));
            // The game's own lamp in its helmet, as its prefab has it: 56 cm right of the head, 27 above, 9 behind.
            var game = ShipLight.FromHead(new Vector3(0.556f, 0.273f, -0.194f), at, turn, Vector3.one);
            Assert.Equal(0.556f, game.x, 3);
            Assert.Equal(0.273f, game.y, 2);
            Assert.Equal(-0.094f, game.z, 2);
            var skew = new Quaternion(0f, Mathf.Sin(10f * Mathf.Deg2Rad), 0f, Mathf.Cos(10f * Mathf.Deg2Rad));
            var scale = new Vector3(2f, 2f, 2f);
            var head = new Vector3(-0.2f, 0.08f, 0.06f);
            var back = ShipLight.FromHead(ShipLight.InHelmet(head, at, skew, scale), at, skew, scale);
            Assert.Equal(head.x, back.x, 4);
            Assert.Equal(head.y, back.y, 4);
            Assert.Equal(head.z, back.z, 4);
            // A direction: in a helmet turned 20 degrees to the right, straight ahead of the head is 20 to its left.
            var ahead = ShipLight.InHelmet(new Quaternion(0f, 0f, 0f, 1f), skew) * Vector3.forward;
            Assert.Equal(-Mathf.Sin(20f * Mathf.Deg2Rad), ahead.x, 4);
        }
    }
}
