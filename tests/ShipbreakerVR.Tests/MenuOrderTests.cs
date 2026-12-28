using Xunit;

namespace ShipbreakerVR.Tests
{
    // Which graphic the menus' laser pointers hit when several lie under the spot (MenuOrder).
    public class MenuOrderTests
    {
        [Fact]
        public void TheCanvasesOrderGoesBeforeAllElse()
        {
            Assert.True(MenuOrder.Above(1, 0, 5f, 0, 0, 0, 99, 1f, 9, 99, false));
            Assert.True(MenuOrder.Above(0, 5, 5f, 0, 0, 0, 4, 1f, 9, 99, false));
            Assert.False(MenuOrder.Above(0, 4, 1f, 9, 99, 0, 5, 5f, 0, 0, true));
        }

        // The light behind what is pointed at shows only what its list shows of it.
        [Fact]
        public void TheLightIsCutToTheList()
        {
            var shared = OptionsMath.Shared(new UnityEngine.Rect(0.1f, 0.1f, 0.4f, 0.4f), new UnityEngine.Rect(0.3f, 0f, 0.5f, 0.2f));
            Assert.Equal(0.3f, shared.xMin, 4);
            Assert.Equal(0.1f, shared.yMin, 4);
            Assert.Equal(0.2f, shared.width, 4);
            Assert.Equal(0.1f, shared.height, 4);
            Assert.Equal(0f, OptionsMath.Shared(new UnityEngine.Rect(0f, 0f, 0.1f, 0.1f), new UnityEngine.Rect(0.5f, 0.5f, 0.1f, 0.1f)).width);
        }

        // The further the trigger is pulled, the calmer the beam, well before it presses.
        [Fact]
        public void PullingTheTriggerSteadiesTheBeam()
        {
            Assert.Equal(20f, VrMenuPointer.Steadiness(0f, false), 3);
            Assert.InRange(VrMenuPointer.Steadiness(0.2f, false), 30f, 50f);
            Assert.Equal(60f, VrMenuPointer.Steadiness(VrInput.PressAt, false), 3);
            Assert.Equal(35f, VrMenuPointer.Steadiness(1f, true), 3);
        }

        [Fact]
        public void OnOneCanvasTheLaterDrawnGraphicIsOnTop()
        {
            Assert.True(MenuOrder.Above(0, 0, 1f, 0, 12, 0, 0, 1f, 0, 3, true));
            Assert.False(MenuOrder.Above(0, 0, 1f, 0, 3, 0, 0, 1f, 0, 12, true));
        }

        [Fact]
        public void OfTwoCanvasesTheNearerOneIsOnTopWhateverTheirGraphicsDepth()
        {
            Assert.True(MenuOrder.Above(0, 0, 0.9f, 0, 1, 0, 0, 1f, 5, 50, false));
            Assert.True(MenuOrder.Above(0, 0, 1f, 6, 1, 0, 0, 1f, 5, 50, false));
        }
    }
}
