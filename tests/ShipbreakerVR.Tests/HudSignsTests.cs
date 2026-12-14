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

        // Bottom edge, as Raik's screenshot of 2026-12-15 has the HUD (1920 wide, the bars' outer ends 150 from the
        // middle): the labels reach to 234, the warnings of running low to 375, the flight globe sits 305 left of the
        // middle and 44 above the rows' middle, 65 in radius.
        [Fact]
        public void TheBootGoesBeyondTheWarningsWhichStay()
        {
            var reach = HudSigns.PastGlobe(Mathf.Max(221.5f, 375f), 52f, 8f, -305f, 44f, 65f);
            Assert.Equal(375f, reach, 3);
            Assert.Equal(383f, HudSigns.Spot(reach, -26f, 26f, 8f, 1f).x - 26f, 3);
        }

        [Fact]
        public void TheLampGoesLeftOfTheFlightGlobe()
        {
            // With the warnings counted in it is clear of the globe (370) anyway: it begins 383 left of the middle.
            var reach = HudSigns.PastGlobe(Mathf.Max(234f, 375f), 52f, 8f, 305f, 44f, 65f);
            Assert.Equal(375f, reach, 3);
            Assert.Equal(-383f, HudSigns.Spot(-reach, -26f, 26f, 8f, -1f).x + 26f, 3);
            // Behind the labels alone it would lie in the globe: then it goes beyond the globe.
            Assert.Equal(370f, HudSigns.PastGlobe(234f, 52f, 8f, 305f, 44f, 65f), 3);
            // A globe put elsewhere on the visor, higher or further out, is not in the way.
            Assert.Equal(234f, HudSigns.PastGlobe(234f, 52f, 8f, 305f, 200f, 65f), 3);
            Assert.Equal(234f, HudSigns.PastGlobe(234f, 52f, 8f, 600f, 44f, 65f), 3);
            Assert.Equal(234f, HudSigns.PastGlobe(234f, 52f, 8f, 305f, 44f, 0f), 3);
        }

        // Middle: both side by side about the screen's middle, right above the upper bar.
        [Fact]
        public void InTheMiddleBothSitSideBySideAboveTheBars()
        {
            var lamp = HudSigns.Middle(0f, 26f, 52f, 8f, -1f);
            var boot = HudSigns.Middle(0f, 26f, 52f, 8f, 1f);
            Assert.Equal(52f, lamp.z, 3);
            Assert.Equal(-4f, lamp.x + 26f, 3);
            Assert.Equal(4f, boot.x - 26f, 3);
            Assert.Equal(lamp.y, boot.y, 3);
            // Their lower edge the gap above the bars.
            Assert.Equal(34f, boot.y - 26f, 3);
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
