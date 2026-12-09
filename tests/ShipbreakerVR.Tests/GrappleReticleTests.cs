using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    public class GrappleReticleTests
    {
        [Fact]
        public void NearTargetsAtTheirDepthFarOnesAtInfinity()
        {
            Assert.Equal(0.5f, VrGrappleReticle.DioptersBetween(2f, 5f, 10f), 4);
            Assert.Equal(0.2f, VrGrappleReticle.DioptersBetween(5f, 5f, 10f), 4);
            Assert.Equal(0f, VrGrappleReticle.DioptersBetween(10f, 5f, 10f), 4);
            Assert.Equal(0f, VrGrappleReticle.DioptersBetween(40f, 5f, 10f), 4);
            // No jump at the near limit, and falling all the way between the limits.
            Assert.Equal(0.2f, VrGrappleReticle.DioptersBetween(5.001f, 5f, 10f), 2);
            var last = 0.2f;
            for (var meters = 5.5f; meters < 10f; meters += 0.5f)
            {
                var now = VrGrappleReticle.DioptersBetween(meters, 5f, 10f);
                Assert.True(now < last);
                last = now;
            }
        }

        // The loosening field: red while the joint is whole, green as it gives way, as the game's window colors it.
        [Fact]
        public void TheLooseningFieldTurnsGreenAsTheJointGivesWay()
        {
            Assert.Equal(0f, VrGrappleLoosen.Fill(1f), 4);
            Assert.Equal(0.75f, VrGrappleLoosen.Fill(0.25f), 4);
            Assert.Equal(1f, VrGrappleLoosen.Fill(0f), 4);
            Assert.Equal(0f, VrGrappleLoosen.Fill(1.5f), 4);
        }

        [Fact]
        public void CutOffAtTheEdgeOfTheVisor()
        {
            Assert.True(VrGrappleReticle.Clip(new Rect(0.4f, -0.05f, 0.2f, 0.1f), out var half));
            Assert.Equal(0.4f, half.xMin, 4);
            Assert.Equal(0.5f, half.xMax, 4);
            Assert.Equal(0.1f, half.height, 4);
            Assert.False(VrGrappleReticle.Clip(new Rect(0.55f, 0f, 0.1f, 0.1f), out _));
        }

        [Fact]
        public void TheSameTexturePlacesAsTheVisorQuad()
        {
            Assert.Equal(new Vector2(0f, 0f), VrGrappleReticle.Uv(-0.5f, -0.5f, false));
            Assert.Equal(new Vector2(1f, 1f), VrGrappleReticle.Uv(0.5f, 0.5f, false));
            Assert.Equal(new Vector2(0f, 1f), VrGrappleReticle.Uv(-0.5f, -0.5f, true));
            Assert.Equal(new Vector2(1f, 0f), VrGrappleReticle.Uv(0.5f, 0.5f, true));
        }
    }
}
