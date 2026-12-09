using ShipbreakerVR;
using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    // Loosening by pulling the grapple back (VrGrappleTug).
    public class GrappleTugTests
    {
        [Theory]
        [InlineData(0f, 0f)]
        [InlineData(0.02f, 0f)]
        [InlineData(0.07f, 0.5f)]
        [InlineData(0.12f, 1f)]
        [InlineData(0.3f, 1f)]
        public void APullLoosensFromTwoCentimetersOn(float pull, float share)
        {
            Assert.Equal(share, VrGrappleTug.Gate(pull), 3);
        }

        [Fact]
        public void ThePullCountsFromTheFurthestForward()
        {
            var forward = new Vector3(0f, 0f, 1f);
            var furthest = 0f;
            Assert.Equal(0f, VrGrappleTug.Along(new Vector3(0.1f, 0f, 0.05f), forward, ref furthest), 4);
            Assert.Equal(0.05f, furthest, 4);
            Assert.Equal(0.08f, VrGrappleTug.Along(new Vector3(0f, 0.2f, -0.03f), forward, ref furthest), 4);
        }

        [Fact]
        public void SidewaysDoesNotPull()
        {
            var furthest = 0f;
            Assert.Equal(0f, VrGrappleTug.Along(new Vector3(0.3f, 0f, 0f), new Vector3(0f, 0f, 1f), ref furthest), 4);
        }

        [Fact]
        public void APartComeLooseFeelsTheRopeGraduallyAgain()
        {
            Assert.Equal(VrGrappleTug.CalmForce, VrGrappleTug.CalmShare(0f), 4);
            Assert.True(VrGrappleTug.CalmShare(VrGrappleTug.Calm * 0.5f) < 1f);
            Assert.Equal(1f, VrGrappleTug.CalmShare(VrGrappleTug.Calm), 4);
        }
    }
}
