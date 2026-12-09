using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    public class HudMarkerTests
    {
        // A visor 1 m ahead of a head at the origin, 1.2 m wide and 0.8 m high, facing along z.
        private static Matrix4x4 Visor()
        {
            var visor = Matrix4x4.identity;
            visor.SetColumn(0, new Vector4(1.2f, 0f, 0f, 0f));
            visor.SetColumn(1, new Vector4(0f, 0.8f, 0f, 0f));
            visor.SetColumn(2, new Vector4(0f, 0f, 1f, 0f));
            visor.SetColumn(3, new Vector4(0f, 0f, 1f, 1f));
            return visor;
        }

        [Fact]
        public void APointStraightAheadIsInTheMiddle()
        {
            var place = VrHudMarkers.OnVisor(Visor(), Vector3.zero, new Vector3(0f, 0f, 30f), out var depth);
            Assert.Equal(0f, place.x, 4);
            Assert.Equal(0f, place.y, 4);
            Assert.Equal(30f, depth, 3);
        }

        // Seen from the head, a point 0.3 m right and 0.2 m up at 10 m crosses the visor 3 cm right and 2 cm up.
        [Fact]
        public void APointOffTheMiddleIsWhereItsLineCrossesTheVisor()
        {
            var place = VrHudMarkers.OnVisor(Visor(), Vector3.zero, new Vector3(3f, 2f, 10f), out _);
            Assert.Equal(0.3f / 1.2f, place.x, 4);
            Assert.Equal(0.2f / 0.8f, place.y, 4);
            // Farther out than the visor reaches: beyond 0.5, so the game clamps it to the edge.
            var outside = VrHudMarkers.OnVisor(Visor(), Vector3.zero, new Vector3(10f, 0f, 10f), out _);
            Assert.True(outside.x > 0.5f);
        }

        // Behind the head the depth is negative and the place mirrored, as a camera gives it.
        [Fact]
        public void APointBehindIsMirroredWithANegativeDepth()
        {
            var place = VrHudMarkers.OnVisor(Visor(), Vector3.zero, new Vector3(3f, 2f, -10f), out var depth);
            Assert.True(depth < 0f);
            Assert.True(place.x < 0f && place.y < 0f);
        }
    }
}
