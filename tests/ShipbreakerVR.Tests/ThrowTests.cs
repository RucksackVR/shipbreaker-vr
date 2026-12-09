using System.Collections.Generic;
using ShipbreakerVR;
using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    // Throwing (VrThrow.Peak, VrThrow.AimAssist).
    public class ThrowTests
    {
        // A hand at 90 frames a second, speeding up along x and then slowing and turning off to the side as it opens.
        private static void Throw(out List<float> times, out List<Vector3> at)
        {
            times = new List<float>();
            at = new List<Vector3>();
            var p = Vector3.zero;
            var speeds = new[] { 1f, 2f, 3f, 4f, 5f, 5.5f, 4f, 2.5f, 1.5f, 1f };
            for (var i = 0; i < speeds.Length; i++)
            {
                times.Add(i / 90f);
                at.Add(p);
                var way = i < 6 ? Vector3.right : (Vector3.right + Vector3.forward * 0.8f).normalized;
                p += way * (speeds[i] / 90f);
            }
        }

        [Fact]
        public void TheFastestMomentGivesTheWay()
        {
            Throw(out var times, out var at);
            Assert.True(VrThrow.Peak(times, at, 0.12f, 0.03f, out var speed, out var ago));
            Assert.True(speed.magnitude > 4.2f);
            Assert.True(Vector3.Angle(speed, Vector3.right) < 12f);
            Assert.InRange(ago, 0.02f, 0.07f);
        }

        [Fact]
        public void TheAverageOfTheLastFramesGoesOffToTheSide()
        {
            Throw(out var times, out var at);
            var n = times.Count;
            var average = (at[n - 1] - at[n - 6]) / (times[n - 1] - times[n - 6]);
            Assert.True(Vector3.Angle(average, Vector3.right) > 15f);
        }

        [Fact]
        public void TwoPointsAreEnough()
        {
            Assert.True(VrThrow.Peak(new List<float> { 0f, 0.01f }, new List<Vector3> { Vector3.zero, Vector3.up * 0.02f }, 0.12f, 0.03f, out var speed, out _));
            Assert.Equal(2f, speed.magnitude, 3);
            Assert.False(VrThrow.Peak(new List<float> { 0f }, new List<Vector3> { Vector3.zero }, 0.12f, 0.03f, out _, out _));
        }

        private static Vector3 Yawed(float degrees) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad));

        [Fact]
        public void WithoutTheAidAThrowGoesAsTheHand()
        {
            var thrown = new Vector3(1f, 0f, 3f);
            Assert.Equal(thrown, VrThrow.AimAssist(thrown, Vector3.forward, 0f));
        }

        [Fact]
        public void TheAidTurnsAThrowNearTheLookTowardsItKeepingItsSpeed()
        {
            var thrown = Yawed(10f) * 4f;
            var aimed = VrThrow.AimAssist(thrown, Vector3.forward, 1f);
            Assert.True(Vector3.Angle(aimed, Vector3.forward) < 0.5f);
            Assert.Equal(4f, aimed.magnitude, 3);
            var half = VrThrow.AimAssist(thrown, Vector3.forward, 0.5f);
            Assert.InRange(Vector3.Angle(half, Vector3.forward), 4f, 6f);
        }

        [Theory]
        [InlineData(1f, 1f)]
        [InlineData(2f, 1f)]
        [InlineData(15f, 0.3f)]
        [InlineData(40f, 0.3f)]
        public void HeavyPartsTakeLessOfTheWristsTurn(float mass, float share)
        {
            Assert.Equal(share, VrThrow.SpinShare(mass), 3);
            Assert.InRange(VrThrow.SpinShare(10f), 0.4f, 0.7f);
        }

        [Fact]
        public void AThrowFarOffTheLookIsLeftAlone()
        {
            var thrown = Yawed(45f) * 4f;
            Assert.Equal(thrown, VrThrow.AimAssist(thrown, Vector3.forward, 1f));
        }
    }
}
