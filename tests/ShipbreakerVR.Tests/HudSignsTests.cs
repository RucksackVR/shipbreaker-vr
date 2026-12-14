using ShipbreakerVR;
using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    // The pictograms in the HUD: the magnetic boots right of fuel and oxygen, the helmet lamp left of health and suit
    // (VrHudSign).
    public class HudSignsTests
    {
        // The game's HUD: the bars 22 high in two rows 30 apart, the labels ending some 71 right of the bars' start.
        [Fact]
        public void ThePictureIsAsHighAsBothBarsRightBehindTheirLabels()
        {
            var spot = HudSigns.Spot(71f, -26f, 26f, 8f, 1f);
            Assert.Equal(52f, spot.z, 3);
            Assert.Equal(0f, spot.y, 3);
            // Its left edge the gap behind the labels.
            Assert.Equal(79f, spot.x - spot.z * 0.5f, 3);
        }

        // On the left the labels begin some 84 left of the bars, and the picture ends the gap before them.
        [Fact]
        public void OnTheLeftThePictureEndsRightBeforeTheLabels()
        {
            var spot = HudSigns.Spot(-84f, -26f, 26f, 8f, -1f);
            Assert.Equal(52f, spot.z, 3);
            Assert.Equal(-92f, spot.x + spot.z * 0.5f, 3);
            Assert.Equal(-144f, spot.x - spot.z * 0.5f, 3);
        }

        [Fact]
        public void BarsOfNoHeightGiveNoPicture()
        {
            Assert.Equal(0f, HudSigns.Spot(71f, 5f, 5f, 8f, 1f).z, 3);
            Assert.Equal(0f, HudSigns.Spot(71f, 5f, -5f, 8f, 1f).z, 3);
        }

        [Fact]
        public void TheWarningsOfRunningLowMakeRoomForThePicture()
        {
            // The picture ends at 131, the warnings start at 115: they go 24 to the right, the gap included.
            Assert.Equal(24f, HudSigns.Room(131f, 115f, 8f, 1f), 3);
            // Short labels: the picture ends well before them, and they stay.
            Assert.Equal(0f, HudSigns.Room(90f, 115f, 8f, 1f), 3);
            // On the left: the picture begins at -144, the warnings end at -115: they go 37 to the left.
            Assert.Equal(-37f, HudSigns.Room(-144f, -115f, 8f, -1f), 3);
            Assert.Equal(0f, HudSigns.Room(-90f, -115f, 8f, -1f), 3);
        }

        [Fact]
        public void ThePicturesAreInTheMod()
        {
            var names = typeof(HudSigns).Assembly.GetManifestResourceNames();
            foreach (var name in new[] { "boots", "boots_field", "lamp", "lamp_beam" })
                Assert.Contains("Icons/" + name + ".png", names);
        }
    }
}
