using ShipbreakerVR;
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
    }
}
