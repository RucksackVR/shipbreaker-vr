using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    public class VisorGlassHandShadeTests
    {
        [Fact]
        public void FingerBeforeTheSunShades()
        {
            var head = Vector3.zero;
            var far = Vector3.forward * 2f;
            // A finger crossing the line 40 cm ahead.
            Assert.True(RayShapes.SegmentsCloser(head, far, new Vector3(-0.03f, 0.005f, 0.4f), new Vector3(0.03f, 0.005f, 0.4f), 0.01f));
            // The same finger 5 cm to the side.
            Assert.False(RayShapes.SegmentsCloser(head, far, new Vector3(-0.03f, 0.05f, 0.4f), new Vector3(0.03f, 0.05f, 0.4f), 0.01f));
        }

        [Fact]
        public void PalmBeforeTheSunShades()
        {
            // 30 degrees about up.
            var turn = new Quaternion(0f, 0.258819f, 0f, 0.965926f);
            Assert.True(RayShapes.RayHitsBox(Vector3.zero, Vector3.forward, 2f, new Vector3(0f, 0f, 0.4f), turn, new Vector3(0.02f, 0.05f, 0.05f)));
            // Behind the head, or off to the side: no shade.
            Assert.False(RayShapes.RayHitsBox(Vector3.zero, Vector3.forward, 2f, new Vector3(0f, 0f, -0.4f), turn, new Vector3(0.02f, 0.05f, 0.05f)));
            Assert.False(RayShapes.RayHitsBox(Vector3.zero, Vector3.forward, 2f, new Vector3(0.2f, 0f, 0.4f), turn, new Vector3(0.02f, 0.05f, 0.05f)));
        }
    }
}
