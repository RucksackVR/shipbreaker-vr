using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    // The light round the flight video (VrVideoAmbient.Point): which edge it takes its colour from and how it fades.
    public class VideoAmbientTests
    {
        // A video 60 by 34 degrees, its half sizes at one meter.
        private static readonly float HalfX = Mathf.Tan(30f * Mathf.Deg2Rad), HalfY = Mathf.Tan(17f * Mathf.Deg2Rad);

        private static Vector3 Toward(float yaw, float pitch)
        {
            yaw *= Mathf.Deg2Rad;
            pitch *= Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
        }

        [Fact]
        public void BehindTheVideoTheLightIsFull()
        {
            VrVideoAmbient.Point(new Vector3(0f, 0f, 1f), HalfX, HalfY, out var uv, out var light, out var dark);
            Assert.Equal(0.5f, uv.x, 3);
            Assert.Equal(0.5f, uv.y, 3);
            Assert.Equal(1f, light, 3);
            Assert.True(dark > 0.7f);
        }

        // Left of the video the colour of its left edge, above it of its top edge.
        [Fact]
        public void BesideTheVideoTheNearestEdgesColour()
        {
            VrVideoAmbient.Point(Toward(-50f, 0f), HalfX, HalfY, out var left, out _, out _);
            Assert.Equal(0f, left.x, 3);
            Assert.Equal(0.5f, left.y, 3);
            VrVideoAmbient.Point(Toward(0f, 40f), HalfX, HalfY, out var up, out _, out _);
            Assert.Equal(0.5f, up.x, 3);
            Assert.Equal(1f, up.y, 3);
        }

        [Fact]
        public void TheLightFadesFurtherOut()
        {
            VrVideoAmbient.Point(Toward(-35f, 0f), HalfX, HalfY, out _, out var near, out _);
            VrVideoAmbient.Point(Toward(-60f, 0f), HalfX, HalfY, out _, out var far, out _);
            Assert.True(near > far);
            Assert.True(near > 0.8f);
        }

        // At 90 degrees, the half sphere's rim, nothing is left: no edge shows.
        [Fact]
        public void NothingAtTheRim()
        {
            VrVideoAmbient.Point(Toward(90f, 0f), HalfX, HalfY, out _, out var light, out var dark);
            Assert.Equal(0f, light, 3);
            Assert.Equal(0f, dark, 3);
            VrVideoAmbient.Point(Toward(0f, -90f), HalfX, HalfY, out _, out light, out dark);
            Assert.Equal(0f, light, 3);
            Assert.Equal(0f, dark, 3);
        }
    }
}
