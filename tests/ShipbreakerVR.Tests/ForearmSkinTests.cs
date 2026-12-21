using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    // The forearm's weights spread along a chain from the elbow to the twist bone (VrForearmSkin.Spread).
    public class ForearmSkinTests
    {
        private const int Shoulder = 1, Elbow = 2, Twist = 3, Hand = 4, Finger = 5, TurnA = 6, TurnB = 7;
        private static readonly int[] Between = { TurnA, TurnB };
        private static readonly Vector3 ElbowAt = Vector3.zero;
        private static readonly Vector3 HandAt = new Vector3(0f, 0f, 0.2f);

        private static BoneWeight Weights(int a, float wa, int b = 0, float wb = 0f, int c = 0, float wc = 0f, int d = 0, float wd = 0f) =>
            new BoneWeight { boneIndex0 = a, weight0 = wa, boneIndex1 = b, weight1 = wb, boneIndex2 = c, weight2 = wc, boneIndex3 = d, weight3 = wd };

        private static float On(BoneWeight w, int bone) =>
            (w.boneIndex0 == bone ? w.weight0 : 0f) + (w.boneIndex1 == bone ? w.weight1 : 0f)
            + (w.boneIndex2 == bone ? w.weight2 : 0f) + (w.boneIndex3 == bone ? w.weight3 : 0f);

        // A vertex at `along` of the forearm, off its axis as the sleeve is.
        private static Vector3 At(float along) => new Vector3(0.08f, 0f, 0.2f * along);

        private static BoneWeight SpreadOne(float along, BoneWeight w)
        {
            var weights = new[] { w };
            VrForearmSkin.Spread(new[] { At(along) }, weights, ElbowAt, HandAt, Elbow, Twist, Between, out _);
            return weights[0];
        }

        [Fact]
        public void NearTheElbowItStaysOnTheElbow()
        {
            var w = SpreadOne(0.02f, Weights(Elbow, 0.7f, Shoulder, 0.3f));
            Assert.Equal(0.7f, On(w, Elbow), 4);
            Assert.Equal(0.3f, On(w, Shoulder), 4);
        }

        // Half way along the spread the turn is half way: between the first joint of ours and the second.
        [Fact]
        public void HalfWayAlongTheSpreadItHangsBetweenOurJoints()
        {
            var along = (VrForearmSkin.SpreadFrom + VrForearmSkin.SpreadTo) * 0.5f;
            var w = SpreadOne(along, Weights(Elbow, 0.6f, Twist, 0.4f));
            Assert.Equal(0.5f, On(w, TurnA), 3);
            Assert.Equal(0.5f, On(w, TurnB), 3);
            Assert.Equal(0f, On(w, Elbow), 4);
            Assert.Equal(0f, On(w, Twist), 4);
        }

        // The wrist's rim had some of the elbow: past the spread all of it is on the twist bone, the hand's share stays.
        [Fact]
        public void TheWristLetsGoOfTheElbow()
        {
            var w = SpreadOne(0.95f, Weights(Elbow, 0.23f, Twist, 0.13f, Hand, 0.18f, Finger, 0.46f));
            Assert.Equal(0f, On(w, Elbow), 4);
            Assert.Equal(0.36f, On(w, Twist), 3);
            Assert.Equal(0.18f, On(w, Hand), 3);
            Assert.Equal(0.46f, On(w, Finger), 3);
        }

        // Four bones at most: the smallest goes, the rest still sums to one.
        [Fact]
        public void FourBonesAtMost()
        {
            var weights = new[] { Weights(Elbow, 0.5f, Shoulder, 0.3f, Hand, 0.15f, Finger, 0.05f) };
            var along = VrForearmSkin.SpreadFrom + (VrForearmSkin.SpreadTo - VrForearmSkin.SpreadFrom) * 0.5f;
            VrForearmSkin.Spread(new[] { At(along) }, weights, ElbowAt, HandAt, Elbow, Twist, Between, out var dropped);
            var w = weights[0];
            Assert.Equal(1, dropped);
            Assert.Equal(0f, On(w, Finger), 4);
            Assert.Equal(1f, w.weight0 + w.weight1 + w.weight2 + w.weight3, 4);
            Assert.True(On(w, TurnA) > 0.2f && On(w, TurnB) > 0.2f);
        }

        [Fact]
        public void OtherBonesAloneStayAsTheyAre()
        {
            var weights = new[] { Weights(Hand, 0.6f, Finger, 0.4f) };
            var changed = VrForearmSkin.Spread(new[] { At(0.3f) }, weights, ElbowAt, HandAt, Elbow, Twist, Between, out _);
            Assert.Equal(0, changed);
            Assert.Equal(0.6f, On(weights[0], Hand), 4);
        }

        [Fact]
        public void TheShareGrowsAlongTheForearm()
        {
            Assert.Equal(0f, VrForearmSkin.Share(0f));
            Assert.Equal(0f, VrForearmSkin.Share(VrForearmSkin.SpreadFrom));
            Assert.Equal(1f, VrForearmSkin.Share(VrForearmSkin.SpreadTo));
            Assert.Equal(1f, VrForearmSkin.Share(0.9f));
        }

        // Quaternion.AngleAxis is the engine's own (native) code: built here by hand.
        private static Quaternion Turn(float degrees, Vector3 axis)
        {
            var half = degrees * 0.5f * Mathf.Deg2Rad;
            var s = Mathf.Sin(half);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(half));
        }

        [Fact]
        public void TheTurnAboutTheAxis()
        {
            var axis = Vector3.forward;
            Assert.Equal(70f, VrForearmSkin.TurnAbout(Turn(70f, axis), axis), 2);
            Assert.Equal(-120f, VrForearmSkin.TurnAbout(Turn(-120f, axis), axis), 2);
            // A bend across the axis is no turn about it.
            Assert.Equal(0f, VrForearmSkin.TurnAbout(Turn(40f, Vector3.right), axis), 2);
        }

        // Past half a turn the angle goes on from the last one instead of flipping round, up to the most.
        [Fact]
        public void PastHalfATurnItGoesOn()
        {
            Assert.Equal(190f, VrForearmSkin.Follow(-170f, 175f), 3);
            Assert.Equal(-185f, VrForearmSkin.Follow(175f, -178f), 3);
            Assert.Equal(30f, VrForearmSkin.Follow(30f, 20f), 3);
            // Beyond the most it takes the short way again.
            Assert.Equal(-100f, VrForearmSkin.Follow(-100f, 239f), 3);
        }
    }
}
