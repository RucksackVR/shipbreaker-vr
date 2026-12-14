using ShipbreakerVR;
using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    // The magnetic boots' pictogram in the HUD (VrHudBoots).
    public class HudBootsTests
    {
        // The game's HUD: the bars 22 high in two rows 30 apart, the labels ending some 71 right of the bars' start.
        [Fact]
        public void ThePictureIsAsHighAsBothBarsRightBehindTheirLabels()
        {
            var spot = HudBoots.Spot(71f, -26f, 26f, 8f);
            Assert.Equal(52f, spot.z, 3);
            Assert.Equal(0f, spot.y, 3);
            // Its left edge the gap behind the labels.
            Assert.Equal(79f, spot.x - spot.z * 0.5f, 3);
        }

        [Fact]
        public void BarsOfNoHeightGiveNoPicture()
        {
            Assert.Equal(0f, HudBoots.Spot(71f, 5f, 5f, 8f).z, 3);
            Assert.Equal(0f, HudBoots.Spot(71f, 5f, -5f, 8f).z, 3);
        }

        [Fact]
        public void TheWarningsOfRunningLowMakeRoomForThePicture()
        {
            // The picture ends at 131, the warnings start at 115: they go 24 to the right, the gap included.
            Assert.Equal(24f, HudBoots.Room(131f, 115f, 8f), 3);
            // Short labels: the picture ends well before them, and they stay.
            Assert.Equal(0f, HudBoots.Room(90f, 115f, 8f), 3);
        }

        [Fact]
        public void BothPicturesAreInTheMod()
        {
            var names = typeof(HudBoots).Assembly.GetManifestResourceNames();
            Assert.Contains("Icons/boots.png", names);
            Assert.Contains("Icons/boots_field.png", names);
        }
    }
}
