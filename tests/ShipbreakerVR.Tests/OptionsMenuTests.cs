using ShipbreakerVR;
using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    // The options' wide layout and the laser pointers on it (VrOptionsLayout, VrMenuPointer).
    public class OptionsMenuTests
    {
        // The game's canvas is 1920 x 1080: the menu fills it but for its margins, whatever it is enlarged by.
        [Fact]
        public void TheMenuFillsTheCanvas()
        {
            var size = OptionsMath.GroupSize(new Vector2(1920f, 1080f), 24f, 16f, 1.25f);
            Assert.Equal(1920f - 48f, size.x * 1.25f, 2);
            Assert.Equal(1080f - 32f, size.y * 1.25f, 2);
        }

        // Four tabs keep the game's width; more share the row with its two arrows, none running out of it.
        [Theory]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(7)]
        [InlineData(9)]
        public void AllTabsFitInOneRow(int tabs)
        {
            var width = OptionsMath.TabWidth(1497.6f, tabs, 316f);
            Assert.InRange(width, 100f, 316f);
            Assert.True(tabs * width + 2f * 50f + (tabs + 1) * 5f <= 1497.7f);
            if (tabs == 4) Assert.Equal(316f, width, 3);
        }

        // Rows hang from the list's top by their middles, 50 high and 15 apart.
        [Fact]
        public void ARowBeginsWhereItsUpperEdgeIs()
        {
            Assert.Equal(0f, OptionsMath.TopOf(-25f, 50f, 0.5f), 3);
            Assert.Equal(130f, OptionsMath.TopOf(-155f, 50f, 0.5f), 3);
        }

        [Fact]
        public void ABeamMeetsTheMenuWhereItPoints()
        {
            Assert.True(OptionsMath.OnMenu(new Vector3(0f, 0f, -2f), new Vector3(0f, 0f, 1f), 0.02f, out var at, out var along));
            Assert.Equal(0.5f, at.x, 4);
            Assert.Equal(0.5f, at.y, 4);
            Assert.Equal(2f, along, 4);
            Assert.True(OptionsMath.OnMenu(new Vector3(0f, 0f, -2f), new Vector3(0.1f, -0.2f, 1f), 0.02f, out at, out _));
            Assert.Equal(0.7f, at.x, 4);
            Assert.Equal(0.1f, at.y, 4);
        }

        [Fact]
        public void ABeamBesideOrAwayFromTheMenuDoesNot()
        {
            Assert.False(OptionsMath.OnMenu(new Vector3(0f, 0f, -2f), new Vector3(0.5f, 0f, 1f), 0.02f, out _, out _));
            Assert.False(OptionsMath.OnMenu(new Vector3(0f, 0f, -2f), new Vector3(0f, 0f, -1f), 0.02f, out _, out _));
            Assert.False(OptionsMath.OnMenu(new Vector3(0f, 0f, -2f), new Vector3(1f, 0f, 0f), 0.02f, out _, out _));
        }

        // The bar follows the beam from end to end and no further; a handle as long as the bar has nowhere to go.
        [Fact]
        public void TheScrollBarFollowsTheBeam()
        {
            Assert.Equal(1f, OptionsMath.BarValue(250f, -300f, 600f, 100f), 3);
            Assert.Equal(0f, OptionsMath.BarValue(-250f, -300f, 600f, 100f), 3);
            Assert.Equal(0.5f, OptionsMath.BarValue(0f, -300f, 600f, 100f), 3);
            Assert.Equal(1f, OptionsMath.BarValue(900f, -300f, 600f, 100f), 3);
            Assert.Equal(1f, OptionsMath.BarValue(0f, -300f, 600f, 600f), 3);
        }
    }
}
