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
