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
        public void TheKneeKeepsBothLengthsAndBendsForward()
        {
            var hip = new Vector3(0f, 0.9f, 0f);
            var ankle = new Vector3(0f, 0.12f, 0.05f);
            var knee = VrMagBoots.Knee(hip, ankle, 0.42f, 0.4f, Vector3.forward);
            Assert.Equal(0.42f, (knee - hip).magnitude, 3);
            Assert.Equal(0.4f, (ankle - knee).magnitude, 3);
            Assert.True(knee.z > 0.05f);
        }

        [Fact]
        public void AnAnkleOutOfReachGetsAStraightLeg()
        {
            var hip = new Vector3(0f, 1f, 0f);
            var knee = VrMagBoots.Knee(hip, Vector3.zero, 0.4f, 0.4f, Vector3.forward);
            Assert.Equal(0.6f, knee.y, 3);
            Assert.Equal(0f, knee.z, 3);
        }

        [Fact]
        public void AStepLiftsTheFootHalfwayAndSetsItDown()
        {
            var from = Vector3.zero;
            var to = new Vector3(0f, 0f, 0.3f);
            Assert.Equal(0.07f, VrMagBoots.StepPoint(from, to, Vector3.up, 0.07f, 0.5f).y, 3);
            Assert.Equal(0.15f, VrMagBoots.StepPoint(from, to, Vector3.up, 0.07f, 0.5f).z, 3);
            Assert.Equal(0f, VrMagBoots.StepPoint(from, to, Vector3.up, 0.07f, 1f).y, 3);
            Assert.Equal(0.3f, VrMagBoots.StepPoint(from, to, Vector3.up, 0.07f, 1f).z, 3);
        }

        [Fact]
        public void TheStickWalksSlowlyAndNotInItsDeadzone()
        {
            Assert.Equal(Vector3.zero, VrMagBoots.WalkWanted(new Vector2(0.1f, 0.1f), Vector3.forward, Vector3.right, VrMagBoots.WalkSpeed, 0.2f));
            var full = VrMagBoots.WalkWanted(new Vector2(0f, 1f), Vector3.forward, Vector3.right, VrMagBoots.WalkSpeed, 0.2f);
            Assert.Equal(VrMagBoots.WalkSpeed, full.z, 3);
            Assert.True(VrMagBoots.WalkSpeed <= 1f);
        }

        [Fact]
        public void BetweenAlikeSurfacesTheNearerWins()
        {
            Assert.True(VrMagBoots.Score(Vector3.up, Vector3.up, 0.05f, 0.2f) > VrMagBoots.Score(Vector3.up, Vector3.up, 0.15f, 0.2f));
        }
    }
}
