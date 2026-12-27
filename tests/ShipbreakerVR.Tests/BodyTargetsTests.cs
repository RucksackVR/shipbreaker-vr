using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    // VrBody's targets (BodyTargets): a body the physics left on an older target of the mod's is not taken over.
    public class BodyTargetsTests
    {
        // A turn round the up axis, built by hand: Quaternion.Euler needs the engine.
        private static Quaternion Yaw(float degrees)
        {
            var half = degrees * Mathf.Deg2Rad * 0.5f;
            return new Quaternion(0f, Mathf.Sin(half), 0f, Mathf.Cos(half));
        }

        // The case of 2026-12-08: the body sat on a target for many calls while new ones came, each a little further.
        [Fact]
        public void ABodyStalledOnAnOlderTargetIsStillTheMods()
        {
            var targets = new BodyTargets();
            for (var call = 0; call < 60; call++) targets.Add(Yaw(call * 0.5f), call / 80f);
            Assert.True(targets.Has(Yaw(0f), 59 / 80f));
            Assert.True(targets.Has(Yaw(10f), 59 / 80f));
        }

        [Fact]
        public void ARotationTheModNeverSetIsNot()
        {
            var targets = new BodyTargets();
            for (var call = 0; call < 60; call++) targets.Add(Yaw(call * 0.5f), call / 80f);
            Assert.False(targets.Has(Yaw(90f), 59 / 80f));
            Assert.False(targets.Has(Yaw(0.25f), 59 / 80f));
        }

        [Fact]
        public void ATargetOlderThanTwoSecondsCountsNoMore()
        {
            var targets = new BodyTargets();
            targets.Add(Yaw(5f), 0f);
            targets.Add(Yaw(6f), 1f);
            Assert.True(targets.Has(Yaw(5f), 1.9f));
            Assert.False(targets.Has(Yaw(5f), 2.1f));
            Assert.True(targets.Has(Yaw(6f), 2.1f));
        }

        [Fact]
        public void ClearForgetsAll()
        {
            var targets = new BodyTargets();
            targets.Add(Yaw(5f), 0f);
            targets.Clear();
            Assert.False(targets.Has(Yaw(5f), 0f));
        }

        // More calls than there is room for: the oldest go first, the newest stay.
        [Fact]
        public void TheNewestStayWhenTheRoomRunsOut()
        {
            var targets = new BodyTargets();
            for (var call = 0; call < 700; call++) targets.Add(Yaw(call * 0.1f), call / 1000f);
            Assert.True(targets.Has(Yaw(69.9f), 0.7f));
            Assert.False(targets.Has(Yaw(0f), 0.7f));
        }
    }
}
