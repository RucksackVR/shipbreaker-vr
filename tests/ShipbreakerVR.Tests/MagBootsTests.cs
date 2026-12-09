using ShipbreakerVR;
using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    // Which surface the magnetic boots take (VrMagBoots).
    public class MagBootsTests
    {
        private static Vector3 Tipped(float degrees) => new Vector3(0f, Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        [Fact]
        public void TheFloorTheFeetPointAtCounts()
        {
            Assert.True(VrMagBoots.Faces(Vector3.up, Tipped(15f)));
        }

        [Fact]
        public void AWallBesideDoesNot()
        {
            Assert.False(VrMagBoots.Faces(Vector3.right, Tipped(15f)));
        }

        [Fact]
        public void TheWayTheFeetPointComesBeforeNearness()
        {
            var up = Tipped(15f);
            // The floor at the edge of reach, a slope 40 degrees off right at the soles.
            var floor = VrMagBoots.Score(Vector3.up, up, 0.2f, 0.2f);
            var slope = VrMagBoots.Score(Tipped(-25f), up, 0f, 0.2f);
            Assert.True(floor > slope);
        }

        [Fact]
        public void BetweenAlikeSurfacesTheNearerWins()
        {
            Assert.True(VrMagBoots.Score(Vector3.up, Vector3.up, 0.05f, 0.2f) > VrMagBoots.Score(Vector3.up, Vector3.up, 0.15f, 0.2f));
        }
    }
}
