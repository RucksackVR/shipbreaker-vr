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
            Assert.Equal(Vector3.zero, VrMagBoots.WalkWanted(new Vector2(0.1f, 0.1f), Vector3.forward, Vector3.right, 0.8f, 0.2f));
            var full = VrMagBoots.WalkWanted(new Vector2(0f, 1f), Vector3.forward, Vector3.right, 0.8f, 0.2f);
            Assert.Equal(0.8f, full.z, 3);
        }

        // Raik, 2026-12-10: the legs trailed the upper body. A foot lands ahead of where its hip will be, not behind it.
        [Fact]
        public void AFootLandsAheadOfWhereItsHipWillBe()
        {
            var speed = new Vector3(0f, 0f, 0.8f);
            var swing = VrMagBoots.SwingTime(0.8f);
            var half = VrMagBoots.HalfStance(swing);
            var landing = VrMagBoots.Landing(Vector3.zero, speed, swing, VrMagBoots.Lead(speed, half, 1f));
            var hipThen = speed.z * swing;
            Assert.True(landing.z > hipThen + 0.2f);
            Assert.Equal(hipThen + 0.8f * half, landing.z, 3);
        }

        // Raik, 2026-12-10: walking to the right, the left leg went through the right one.
        [Fact]
        public void TheLeftFootNeverLandsBeyondTheRightOne()
        {
            var right = new Vector3(0.4f, 0f, 0f);
            var crossed = VrMagBoots.KeptApart(new Vector3(0.6f, 0f, 0f), right, Vector3.right, -1f, 0.17f);
            Assert.Equal(0.23f, crossed.x, 3);
            var fine = VrMagBoots.KeptApart(new Vector3(0.1f, 0f, 0.2f), right, Vector3.right, -1f, 0.17f);
            Assert.Equal(0.1f, fine.x, 3);
            Assert.Equal(0.2f, fine.z, 3);
        }

        [Fact]
        public void SidewaysIsSlowerAndForwardIsNot()
        {
            var slowed = VrMagBoots.SlowedSideways(new Vector3(0.8f, 0f, 0.6f), Vector3.right, 0.5f);
            Assert.Equal(0.4f, slowed.x, 3);
            Assert.Equal(0.6f, slowed.z, 3);
        }

        // Raik, 2026-12-10: crouched in front of a switch low on the wall he could not get down to it. The body no
        // longer gives way; the model bends forward at the neck so its hips stay above the surface.
        [Fact]
        public void StandingOrCrouchedOnTheLegsNothingBends()
        {
            Assert.Equal(0f, VrMagBoots.BendAngle(1.6f, 0.6f, 0.4f));
            Assert.Equal(0f, VrMagBoots.BendAngle(1.0f, 0.6f, 0.4f));
        }

        [Fact]
        public void LowerThanTheLegsFoldTheBodyBendsSoTheHipsStayUp()
        {
            var bend = VrMagBoots.BendAngle(0.7f, 0.6f, 0.4f);
            // The hips end at the floor asked for: neck height less the spine's upright part.
            Assert.Equal(0.4f, 0.7f - 0.6f * UnityEngine.Mathf.Cos(bend * UnityEngine.Mathf.Deg2Rad), 3);
            Assert.InRange(bend, 55f, 65f);
        }

        [Fact]
        public void TheHeadAtTheFloorBendsNoFurtherThanNearlyFlat()
        {
            Assert.Equal(85f, VrMagBoots.BendAngle(0.2f, 0.6f, 0.4f), 3);
        }

        // Raik, 2026-12-10: standing for real, the suit should always stand straight. Standing tall follows the head
        // up at once and down slowly while it is only a little below; a real crouch keeps its reference.
        [Fact]
        public void StandingTallComesDownToAHeadALittleBelow()
        {
            Assert.Equal(1.70f, VrMagBoots.StandingTall(1.65f, 1.70f, 0.01f), 3);
            var relaxed = 1.70f;
            for (var i = 0; i < 400; i++) relaxed = VrMagBoots.StandingTall(relaxed, 1.63f, 0.01f);
            Assert.Equal(1.63f, relaxed, 3);
        }

        [Fact]
        public void ARealCrouchKeepsStandingTallWhereItWas()
        {
            var standing = 1.70f;
            for (var i = 0; i < 1000; i++) standing = VrMagBoots.StandingTall(standing, 1.20f, 0.01f);
            Assert.Equal(1.70f, standing, 3);
        }

        [Fact]
        public void AStrideIsNoLongerThanTheLegReaches()
        {
            var lead = VrMagBoots.Lead(new Vector3(0f, 0f, 1.4f), 0.4f, 0.3f);
            Assert.Equal(0.3f, lead.magnitude, 3);
        }

        [Fact]
        public void AStraightLegReachesLittleAndASaggingHipMore()
        {
            var straight = VrMagBoots.StrideReach(0.78f, 0.77f);
            var sagging = VrMagBoots.StrideReach(0.78f, 0.77f - 0.04f);
            Assert.InRange(straight, 0.05f, 0.15f);
            Assert.True(sagging > straight + 0.08f);
        }

        // Walking, the hips stay up: where the stride of a natural step would be longer than the legs reach, the
        // steps get quicker instead, and only what the quickest step does not cover takes the hips down.
        [Fact]
        public void WalkingFastTheStepsGetQuickerNotTheHipsLower()
        {
            // The suit: 0.787 from hip to ankle, standing with the hips 0.775 above the ankle, ankle and ball 0.16.
            const float leg = 0.787f, hips = 0.775f, ankle = 0.162f, ball = 0.16f;
            var reach = VrMagBoots.StrideReach(leg, hips) + VrMagBoots.TrailReach(leg, hips, ankle, ball);
            // A slow walk keeps its natural step.
            Assert.Equal(VrMagBoots.SwingTime(0.5f), VrMagBoots.SwingFor(0.5f, reach), 4);
            // A fast one steps quicker, and its stride is within the legs' reach.
            var swing = VrMagBoots.SwingFor(1.25f, reach);
            Assert.True(swing < VrMagBoots.SwingTime(1.25f));
            Assert.True(swing >= 0.24f);
            Assert.True(2f * 1.25f * VrMagBoots.HalfStance(swing) <= reach || swing <= 0.2401f);
            // The hips come down no more than 3 cm even at the fastest walk, and not at all at a slow one.
            Assert.Equal(0f, VrMagBoots.WalkSag(0.5f, leg, hips, ankle, ball), 4);
            Assert.InRange(VrMagBoots.WalkSag(1.4f, leg, hips, ankle, ball), 0f, 0.03f);
        }

        [Fact]
        public void StandingStillTheHipsDoNotSag()
        {
            Assert.Equal(0f, VrMagBoots.BobDepth(0f, 0.787f, 0.775f, 0.162f, 0.16f, 0f), 4);
            Assert.Equal(0f, VrMagBoots.WalkSag(0f, 0.787f, 0.775f, 0.162f, 0.16f), 4);
            // Faster, the bob is deeper.
            Assert.True(VrMagBoots.BobDepth(1.4f, 0.787f, 0.775f, 0.162f, 0.16f, 0.045f) > VrMagBoots.BobDepth(0.9f, 0.787f, 0.775f, 0.162f, 0.16f, 0.045f));
        }

        [Fact]
        public void FasterWalkingTakesQuickerSteps()
        {
            Assert.True(VrMagBoots.SwingTime(1.4f) < VrMagBoots.SwingTime(0.4f));
        }

        // Raik, 2026-12-10: crouching for real pushed him up again. The legs take the crouch down to folded legs.
        [Fact]
        public void TheLegsTakeACrouchOfHalfAMeter()
        {
            Assert.True(VrMagBoots.MostCrouch(0.78f, 0.12f) > 0.6f);
        }

        [Fact]
        public void TheFloorsMeetWellBeforeTheHeadIsOnTheFloor()
        {
            // A player with the eyes at 1.64 in a suit with them at 1.84: 20 cm to make up, all of it 66 cm down.
            Assert.Equal(0f, VrMagBoots.Lowered(0f, 1.84f, 1.64f), 3);
            Assert.Equal(0.328f + 0.1f, VrMagBoots.Lowered(0.328f, 1.84f, 1.64f), 3);
            Assert.Equal(0.656f + 0.2f, VrMagBoots.Lowered(0.656f, 1.84f, 1.64f), 3);
            Assert.Equal(0.85f + 0.2f, VrMagBoots.Lowered(0.85f, 1.84f, 1.64f), 3);
            Assert.Equal(1.84f, VrMagBoots.Lowered(1.64f, 1.84f, 1.64f), 3);
        }

        [Fact]
        public void TheBodyIsNeverLoweredFarMoreOrLessThanTheHead()
        {
            // Eyes taken no lower than the suit's over 1.4 and no higher than over 0.85.
            Assert.Equal(1f + (1.82f - 1.3f), VrMagBoots.Lowered(1f, 1.82f, 0.9f), 3);
            Assert.Equal(1f + (1.82f - 1.82f / 0.85f), VrMagBoots.Lowered(1f, 1.82f, 2.5f), 3);
            Assert.Equal(1f, VrMagBoots.Lowered(1f, 1.82f, 0f), 3);
        }

        [Fact]
        public void TheHipsComeDownOnlyForALegThatWouldNotReach()
        {
            Assert.Equal(0f, VrMagBoots.ReachSag(0.778f, 0.1f, 0.786f), 4);
            Assert.Equal(0.778f - Mathf.Sqrt(0.786f * 0.786f - 0.25f * 0.25f), VrMagBoots.ReachSag(0.778f, 0.25f, 0.786f), 4);
            Assert.Equal(0.5f, VrMagBoots.ReachSag(0.5f, 0.9f, 0.786f), 4);
        }

        [Fact]
        public void AKneeReachesTheFloorOnceTheHipsAreAThighAboveIt()
        {
            // Hips 0.94 above the surface standing, thigh 0.32, the knee joint 0.165 above the surface lying on it.
            Assert.Equal(0.455f, VrMagBoots.KneelFrom(0.94f, 0.32f, 0.165f), 3);
            Assert.Equal(0f, VrMagBoots.KneeAhead(0.6f, 0.32f, 0.165f), 3);
            Assert.Equal(0f, VrMagBoots.KneeAhead(0.485f, 0.32f, 0.165f), 3);
            Assert.Equal(Mathf.Sqrt(0.32f * 0.32f - 0.2f * 0.2f), VrMagBoots.KneeAhead(0.365f, 0.32f, 0.165f), 3);
            Assert.Equal(0.32f, VrMagBoots.KneeAhead(0.1f, 0.32f, 0.165f), 3);
        }

        [Fact]
        public void ASmallBendIsFollowedAsBeforeAndASlopeNoFasterThanItsTurn()
        {
            Assert.Equal(5f * (1f - Mathf.Exp(-0.02f / 0.2f)), VrMagBoots.TurnStep(5f, 0.02f), 4);
            Assert.Equal(50f * 0.02f, VrMagBoots.TurnStep(35f, 0.02f), 4);
        }

        [Fact]
        public void WhereASlopeBeginsTheSurfaceAheadMayBeFurtherOffThanAStep()
        {
            Assert.Equal(0f, VrMagBoots.SlopeRise(0f, 0.35f), 4);
            Assert.Equal(0.35f * Mathf.Tan(35f * Mathf.Deg2Rad), VrMagBoots.SlopeRise(35f, 0.35f), 4);
            Assert.Equal(VrMagBoots.SlopeRise(42f, 0.35f), VrMagBoots.SlopeRise(80f, 0.35f), 4);
        }

        [Fact]
        public void JustSwitchedOnOrWithTheButtonHeldTheBootsCatchFromFurther()
        {
            Assert.True(VrMagBoots.Catching(0.5f, false));
            Assert.False(VrMagBoots.Catching(1.5f, false));
            Assert.True(VrMagBoots.Catching(30f, true));
            Assert.True(VrMagBoots.HoldReach(true) > VrMagBoots.HoldReach(false));
        }

        [Fact]
        public void ASurfaceLyingAsBeforeALittleLowerMakesTheSlantAStep()
        {
            Assert.True(VrMagBoots.LevelAgain(3f, -0.2f, 0.45f));
            Assert.True(VrMagBoots.LevelAgain(0f, 0.4f, 0.45f));
            Assert.False(VrMagBoots.LevelAgain(30f, -0.2f, 0.45f));
            Assert.False(VrMagBoots.LevelAgain(0f, -0.7f, 0.45f));
        }

        [Fact]
        public void WithTheEyesHeightAsTrackedTheHeadIsAsHighAboveTheGamesFloorAsAboveTheRealOne()
        {
            // Standing with the eyes at 1.58 in a suit with them at 1.82; kneeling, the head 0.70 above the real floor.
            var lowered = VrMagBoots.Lowered(1.58f - 0.70f, 1.82f, 1.58f);
            Assert.Equal(0.70f, 1.82f - lowered, 3);
            Assert.True(VrMagBoots.PlausibleEyes(1.58f));
            Assert.False(VrMagBoots.PlausibleEyes(0.3f));
        }

        [Fact]
        public void LettingGoOrPushingBackStopsTheWalkAtOnce()
        {
            var ahead = new Vector3(0f, 0f, 0.8f);
            Assert.True(VrMagBoots.WalkRate(ahead, Vector3.zero) >= 5f);
            Assert.True(VrMagBoots.WalkRate(ahead, -ahead) >= 5f);
            Assert.True(VrMagBoots.WalkRate(ahead * 0.5f, ahead) < 2f);
            Assert.True(VrMagBoots.WalkRate(ahead, ahead * 0.5f) < 2f);
        }

        [Theory]
        [InlineData(0.70f)]
        [InlineData(0.58f)]
        [InlineData(0.49f)]
        [InlineData(0.40f)]
        [InlineData(0.30f)]
        [InlineData(0.20f)]
        public void TheSetUpLegReachesFromItsHipToItsFoot(float hipHeight)
        {
            const float thigh = 0.32f, shin = 0.467f, ankle = 0.162f, ball = 0.16f;
            VrMagBoots.SetUpLeg(hipHeight, thigh, shin, ankle, ball, out var rise, out var lean, out var heel);
            var knee = hipHeight + thigh * Mathf.Sin(rise * Mathf.Deg2Rad);
            var ankleHeight = ankle * Mathf.Cos(heel * Mathf.Deg2Rad) + ball * Mathf.Sin(heel * Mathf.Deg2Rad);
            Assert.Equal(knee, ankleHeight + shin * Mathf.Cos(lean * Mathf.Deg2Rad), 2);
            Assert.InRange(heel, 0f, 35f);
            // The knee is never bent more than 160 degrees: the shin at most 70 forward of a level thigh.
            Assert.InRange(lean, 0f, 70.01f);
        }

        [Fact]
        public void KneelingTheSetUpThighIsLevelAndTheHeelLifts()
        {
            VrMagBoots.SetUpLeg(0.49f, 0.32f, 0.467f, 0.162f, 0.16f, out var rise, out var lean, out var heel);
            Assert.Equal(0f, rise, 3);
            Assert.InRange(heel, 8f, 25f);
            Assert.InRange(lean, 43f, 60f);
            // Standing over it, the foot stays flat.
            VrMagBoots.SetUpLeg(0.58f, 0.32f, 0.467f, 0.162f, 0.16f, out rise, out lean, out heel);
            Assert.Equal(0f, heel, 3);
            Assert.Equal(0f, rise, 3);
        }

        [Fact]
        public void BetweenAlikeSurfacesTheNearerWins()
        {
            Assert.True(VrMagBoots.Score(Vector3.up, Vector3.up, 0.05f, 0.2f) > VrMagBoots.Score(Vector3.up, Vector3.up, 0.15f, 0.2f));
        }

        // Standing, the feet follow the hips sooner than crouched (Raik, 2026-12-11).
        [Fact]
        public void AStandingBodysFeetFollowSoonerThanACrouchedOnes()
        {
            Assert.Equal(0.12f, VrMagBoots.StandStep(0f), 4);
            Assert.Equal(0.2f, VrMagBoots.StandStep(1f), 4);
            Assert.Equal(0.2f, VrMagBoots.StandStep(3f), 4);
            Assert.True(VrMagBoots.StandStep(0.5f) > VrMagBoots.StandStep(0f) && VrMagBoots.StandStep(0.5f) < VrMagBoots.StandStep(1f));
        }

        // A side step: the foot on the side the hips went to goes first, neither while they are over the middle.
        [Theory]
        [InlineData(0.12f, 1)]
        [InlineData(-0.12f, 0)]
        [InlineData(0.02f, -1)]
        [InlineData(-0.02f, -1)]
        [InlineData(0f, -1)]
        public void TheFootOnTheSideTheHipsWentToLeads(float toRight, int foot)
        {
            Assert.Equal(foot, VrMagBoots.Leader(toRight));
        }

        // Kneeling upright the hips sit lower than with a hand down at the floor, so the upper body stays upright.
        [Fact]
        public void KneelingUprightTheHipsSitLowerThanReachingDown()
        {
            Assert.Equal(1f, VrMagBoots.ReachingDown(0.1f), 4);
            Assert.Equal(0f, VrMagBoots.ReachingDown(0.45f), 4);
            Assert.Equal(0.5f, VrMagBoots.ReachingDown(0.3f), 4);
            Assert.Equal(0.12f, VrMagBoots.KneelHipFloor(0f), 4);
            Assert.Equal(0.19f, VrMagBoots.KneelHipFloor(1f), 4);
            // Upright, a suit whose spine is 0.6 long with its neck 0.75 up bends where it stood upright before.
            Assert.Equal(0f, VrMagBoots.BendAngle(0.75f, 0.6f, VrMagBoots.KneelHipFloor(0f)), 3);
            Assert.True(VrMagBoots.BendAngle(0.75f, 0.6f, VrMagBoots.KneelHipFloor(1f)) > 15f);
        }

        // A real jump leaves standing tall where it was: after landing the body stands, it does not kneel.
        [Fact]
        public void ARealJumpDoesNotRaiseStandingTall()
        {
            var airborne = -1f;
            var standing = 1.65f;
            // Up past standing tall at 2 m/s, 30 cm high, down again within half a second.
            foreach (var head in new[] { 1.70f, 1.85f, 1.95f, 1.85f, 1.70f })
            {
                standing = VrMagBoots.StandingTall(standing, head, 0.1f, 2f, ref airborne);
                Assert.Equal(1.65f, standing, 4);
                Assert.True(airborne >= 0f);
            }
            // Landed, the knees giving a little: standing tall as before (it only eases down as it always does).
            standing = VrMagBoots.StandingTall(standing, 1.60f, 0.1f, -2f, ref airborne);
            Assert.InRange(standing, 1.64f, 1.65f);
            Assert.True(airborne < 0f);
        }

        // Standing up or stretching, slower than a jump, raises standing tall at once as before.
        [Fact]
        public void StandingUpSlowlyRaisesStandingTall()
        {
            var airborne = -1f;
            Assert.Equal(1.7f, VrMagBoots.StandingTall(1.65f, 1.7f, 0.1f, 0.5f, ref airborne), 4);
            Assert.True(airborne < 0f);
        }

        // A head that stays up after what began as a jump stands that tall after all.
        [Fact]
        public void AHeadThatStaysUpStandsThatTall()
        {
            var airborne = -1f;
            var standing = 1.2f;
            for (var i = 0; i < 9; i++) standing = VrMagBoots.StandingTall(standing, 1.65f, 0.1f, i == 0 ? 2f : 0f, ref airborne);
            Assert.Equal(1.2f, standing, 4);
            standing = VrMagBoots.StandingTall(standing, 1.65f, 0.1f, 0f, ref airborne);
            Assert.Equal(1.65f, standing, 4);
            Assert.True(airborne < 0f);
        }

        // A foot left behind its hip comes onto its ball, as far as its leg needs; one below or ahead of the hip stays flat.
        [Fact]
        public void AFootLeftBehindRollsOntoItsBall()
        {
            // Below the hip, the leg long enough: flat.
            Assert.Equal(0f, VrMagBoots.HeelFor(-0.16f, 0f, 0.9f, 0.78f, 0.16f, 0.16f, 30f), 3);
            // Ahead of the hip: flat, whatever the leg.
            Assert.Equal(0f, VrMagBoots.HeelFor(-0.5f, 0f, 0.9f, 0.78f, 0.16f, 0.16f, 30f), 3);
            // The hip 0.3 ahead of the ankle, too far for a flat foot: the heel comes up, and the leg just reaches.
            var heel = VrMagBoots.HeelFor(0.14f, 0f, 0.9f, 0.78f, 0.16f, 0.16f, 30f);
            Assert.InRange(heel, 1f, 29f);
            VrMagBoots.HeelAnkle(heel, 0.16f, 0.16f, out var back, out var up);
            Assert.Equal(0.78f, Mathf.Sqrt((0.14f + back) * (0.14f + back) + (0.9f - up) * (0.9f - up)), 2);
            // Much too far: no more than the most.
            Assert.Equal(30f, VrMagBoots.HeelFor(0.6f, 0f, 0.9f, 0.78f, 0.16f, 0.16f, 30f), 3);
        }

        // A standing body's tracked lean leaves the feet below the hips; a bend the boots ask for, or a crouch, does not.
        [Fact]
        public void ATrackedLeanStandingLeavesTheFeetBelowTheHips()
        {
            Assert.Equal(0f, VrMagBoots.FeetStay(1f, 0f), 4);
            Assert.Equal(1f, VrMagBoots.FeetStay(0f, 0f), 4);
            Assert.Equal(1f, VrMagBoots.FeetStay(1f, 1f), 4);
            Assert.Equal(0.5f, VrMagBoots.FeetStay(0.5f, 0f), 4);
        }

        // The tracked spine's tilt bends the body by all of it from 12 degrees on, by nothing while standing straight.
        [Fact]
        public void TheSpinesTiltCountsInFull()
        {
            Assert.Equal(0f, VrBodyTracking.LeanAngle(0f), 4);
            Assert.Equal(0f, VrBodyTracking.LeanAngle(4f), 4);
            Assert.True(VrBodyTracking.LeanAngle(5f) < 0.5f);
            Assert.Equal(19f, VrBodyTracking.LeanAngle(19f), 4);
            Assert.Equal(33f, VrBodyTracking.LeanAngle(33f), 4);
            Assert.Equal(75f, VrBodyTracking.LeanAngle(120f), 4);
            // No jump on the way in.
            for (var a = 0f; a < 20f; a += 0.5f) Assert.True(VrBodyTracking.LeanAngle(a + 0.5f) - VrBodyTracking.LeanAngle(a) < 1.6f);
        }

        // A knee goes down by the hips' height: bent forward with the hips up it stays up.
        [Fact]
        public void AKneeGoesDownOnlyWithTheHipsLow()
        {
            // Bent forward, the head far down, the hips at 0.95: no knee.
            Assert.False(VrMagBoots.KneeGoesDown(0.95f, 0.32f, 0.165f, 0.03f, false));
            // The hips at the height a knee reaches the floor from, less the band: down.
            Assert.False(VrMagBoots.KneeGoesDown(0.47f, 0.32f, 0.165f, 0.03f, false));
            Assert.True(VrMagBoots.KneeGoesDown(0.45f, 0.32f, 0.165f, 0.03f, false));
            // Down, it stays down a little higher.
            Assert.True(VrMagBoots.KneeGoesDown(0.5f, 0.32f, 0.165f, 0.03f, true));
            Assert.False(VrMagBoots.KneeGoesDown(0.53f, 0.32f, 0.165f, 0.03f, true));
        }

        // To the side the spine's tilt counts from a few degrees on, either way; forward later.
        [Fact]
        public void ATiltToTheSideCountsFromAFewDegrees()
        {
            Assert.Equal(0f, VrBodyTracking.Soft(1f, 1f, 5f), 4);
            Assert.Equal(5f, VrBodyTracking.Soft(5f, 1f, 5f), 4);
            Assert.Equal(-5f, VrBodyTracking.Soft(-5f, 1f, 5f), 4);
            Assert.InRange(VrBodyTracking.Soft(3f, 1f, 5f), 1f, 2f);
            Assert.Equal(19f, VrBodyTracking.Soft(19f, 1f, 5f), 4);
            // Forward, the same 3 degrees are nothing.
            Assert.Equal(0f, VrBodyTracking.Soft(3f, 4f, 12f), 4);
        }

        // How far crouched goes by the hips: bent forward with the hips up is not crouched at all.
        [Fact]
        public void CrouchedGoesByTheHips()
        {
            Assert.Equal(0f, VrMagBoots.CrouchedBy(0f), 4);
            Assert.Equal(1f, VrMagBoots.CrouchedBy(0.55f), 4);
            Assert.Equal(1f, VrMagBoots.CrouchedBy(0.9f), 4);
            Assert.InRange(VrMagBoots.CrouchedBy(0.25f), 0.4f, 0.5f);
            // The head 45 cm down with the body upright takes the hips of a suit 1.83 tall, worn by eyes at 1.67, that far down.
            Assert.InRange(VrMagBoots.Lowered(0.45f, 1.83f, 1.67f), 0.5f, 0.6f);
        }

        // Bent over, standing tall does not come down to the lower head.
        [Fact]
        public void BentOverStandingTallStays()
        {
            var standing = 1.65f;
            for (var i = 0; i < 400; i++) standing = VrMagBoots.StandingTall(standing, 1.57f, 0.01f, true);
            Assert.Equal(1.65f, standing, 4);
            var airborne = -1f;
            Assert.Equal(1.65f, VrMagBoots.StandingTall(1.65f, 1.57f, 0.1f, 0f, ref airborne, true), 4);
            // Not bent, it eases down as before.
            Assert.True(VrMagBoots.StandingTall(1.65f, 1.57f, 0.1f, 0f, ref airborne) < 1.65f);
        }

        // Without body tracking a bend is guessed from the head: ahead of the feet and lower is one, lower over the
        // feet or ahead at standing height is none.
        [Fact]
        public void ABendIsGuessedFromTheHeadAheadAndLower()
        {
            // The suit: eyes 1.83 up standing, hips 0.94, so a torso of 0.89.
            const float hips = 0.94f, torso = 0.89f;
            // Raik's bends of 24, 40 and 57 degrees: the head 27, 41 and 48 cm ahead, the body 11, 24 and 47 cm down.
            Assert.InRange(VrMagBoots.GuessLean(0.27f, 1.83f - 0.11f, hips, torso), 20f, 32f);
            Assert.InRange(VrMagBoots.GuessLean(0.41f, 1.83f - 0.24f, hips, torso), 30f, 45f);
            Assert.InRange(VrMagBoots.GuessLean(0.48f, 1.83f - 0.47f, hips, torso), 35f, 60f);
            // A crouch over the feet.
            Assert.Equal(0f, VrMagBoots.GuessLean(0.03f, 1.3f, hips, torso), 3);
            // A step forward in the room, the head as high as standing.
            Assert.Equal(0f, VrMagBoots.GuessLean(0.4f, 1.83f, hips, torso), 3);
            // The lean never puts the hips above where they stand.
            var lean = VrMagBoots.GuessLean(0.5f, 1.78f, hips, torso);
            Assert.True(1.78f - torso * Mathf.Cos(lean * Mathf.Deg2Rad) <= hips + 0.001f);
        }

        // A gap in the body tracking: the last lean stays half a second and fades over the next half.
        [Fact]
        public void TheLastLeanIsKeptOverAGapInTheTracking()
        {
            Assert.Equal(1f, VrBodyTracking.Kept(0.2f), 4);
            Assert.Equal(1f, VrBodyTracking.Kept(0.5f), 4);
            Assert.Equal(0.5f, VrBodyTracking.Kept(0.75f), 4);
            Assert.Equal(0f, VrBodyTracking.Kept(1.2f), 4);
        }

        // The hips bob with the step: down by what the stride needs while both feet stand, up with a foot half way.
        [Fact]
        public void TheHipsBobWithTheStep()
        {
            const float leg = 0.787f, hips = 0.775f, ankle = 0.162f, ball = 0.16f;
            Assert.Equal(1f, VrMagBoots.Bob(-1f), 4);
            Assert.Equal(1f, VrMagBoots.Bob(0f), 4);
            Assert.Equal(0f, VrMagBoots.Bob(0.5f), 4);
            Assert.Equal(1f, VrMagBoots.Bob(1f), 4);
            // A slow walk needs none; the fastest no more than 5.5 cm (4.5 until the steps got longer, 2026-12-13).
            Assert.Equal(0f, VrMagBoots.BobDepth(0.5f, leg, hips, ankle, ball, VrMagBoots.StrikeReach(0.5f)), 4);
            var deep = VrMagBoots.BobDepth(1.25f, leg, hips, ankle, ball, VrMagBoots.StrikeReach(1.25f));
            Assert.InRange(deep, 0.01f, 0.0551f);
            // With it and the heel's strike the step at 1.25 m/s keeps its natural time, or nearly.
            var reach = VrMagBoots.StrideReach(leg, hips - deep) + VrMagBoots.StrikeReach(1.25f) + VrMagBoots.TrailReach(leg, hips - deep, ankle, ball);
            Assert.True(VrMagBoots.SwingFor(1.25f, reach) >= VrMagBoots.SwingTime(1.25f) - 0.03f);
        }

        // The foot ahead comes down on its heel, the toes up, and reaches further for it.
        [Fact]
        public void TheFootAheadLandsOnItsHeel()
        {
            Assert.Equal(0f, VrMagBoots.ToesUp(0.3f), 4);
            Assert.Equal(0f, VrMagBoots.ToesUp(0.5f), 3);
            Assert.Equal(17f, VrMagBoots.ToesUp(1f), 3);
            Assert.True(VrMagBoots.ToesUp(0.75f) > 5f && VrMagBoots.ToesUp(0.75f) < 17f);
            Assert.Equal(0f, VrMagBoots.StrikeReach(0f), 4);
            Assert.Equal(0.045f, VrMagBoots.StrikeReach(1.25f), 4);
            Assert.True(VrMagBoots.StrikeReach(0.3f) < 0.045f);
        }

        // A step is louder the faster the walk, and never silent.
        [Fact]
        public void AStepIsLouderTheFasterTheWalk()
        {
            Assert.Equal(0.45f, VrBootSteps.Share(0f), 4);
            Assert.Equal(1f, VrBootSteps.Share(1.2f), 4);
            Assert.Equal(1f, VrBootSteps.Share(3f), 4);
            Assert.True(VrBootSteps.Share(0.6f) > VrBootSteps.Share(0.2f));
            Assert.Contains(VrBootSteps.Default, VrBootSteps.Candidates);
            // The right foot plays the right-hand twin of a sound named for the left.
            Assert.Equal("sfx_mech_hands_grab_R", VrBootSteps.ForFoot("sfx_mech_hands_grab_L", 1));
            Assert.Equal("sfx_mech_hands_grab_L", VrBootSteps.ForFoot("sfx_mech_hands_grab_L", 0));
            Assert.Equal("sfx_player_impact_padding", VrBootSteps.ForFoot("sfx_player_impact_padding", 1));
        }

        // The pelvis turns with the step: the hip of the foot ahead goes ahead, a few degrees at most.
        [Fact]
        public void ThePelvisTurnsWithTheStep()
        {
            Assert.Equal(0f, VrMagBoots.PelvisFor(0f), 4);
            // The right foot ahead: turned to the left (negative about up), the right hip forward.
            Assert.True(VrMagBoots.PelvisFor(0.3f) < 0f);
            Assert.Equal(-VrMagBoots.PelvisFor(0.3f), VrMagBoots.PelvisFor(-0.3f), 4);
            Assert.Equal(-8f, VrMagBoots.PelvisFor(2f), 4);
            Assert.Equal(8f, VrMagBoots.PelvisFor(-2f), 4);
            Assert.InRange(Mathf.Abs(VrMagBoots.PelvisFor(0.3f)), 3f, 8f);
        }

        // Walking backwards is the forward walk the other way round: the foot lands behind the body on its ball and is
        // left ahead flat; sideways it is flat both ways.
        [Fact]
        public void BackwardsTheFootLandsOnItsBall()
        {
            const float flat = 0.28f, onBall = 0.52f, strike = 0.045f;
            Assert.Equal(flat + strike, VrMagBoots.AheadReach(flat, onBall, strike, 1f), 4);
            Assert.Equal(onBall, VrMagBoots.BehindReach(flat, onBall, 1f), 4);
            Assert.Equal(flat, VrMagBoots.AheadReach(flat, onBall, strike, 0f), 4);
            Assert.Equal(flat, VrMagBoots.BehindReach(flat, onBall, 0f), 4);
            var back = VrMagBoots.AheadReach(flat, onBall, strike, -1f);
            Assert.True(back > flat + strike && back < onBall);
            Assert.Equal(flat, VrMagBoots.BehindReach(flat, onBall, -1f), 4);
            // Which way a walk goes by the feet; forwards while standing.
            Assert.Equal(1f, VrMagBoots.Toeward(Vector3.forward * 0.8f, Vector3.forward), 4);
            Assert.Equal(-1f, VrMagBoots.Toeward(Vector3.back * 0.3f, Vector3.forward), 4);
            Assert.Equal(0f, VrMagBoots.Toeward(Vector3.right, Vector3.forward), 4);
            Assert.Equal(1f, VrMagBoots.Toeward(Vector3.zero, Vector3.forward), 4);
        }

        // At 1 m/s, the speed Raik walks at, the legs reach the stride of the natural step with the hips' bob, also
        // walking backwards nearly.
        [Fact]
        public void TheLongerStepIsWithinTheLegsReach()
        {
            const float leg = 0.787f, hips = 0.775f, ankle = 0.162f, ball = 0.16f;
            var deep = VrMagBoots.BobDepth(1f, leg, hips, ankle, ball, VrMagBoots.StrikeReach(1f));
            Assert.InRange(deep, 0.01f, 0.055f);
            var flat = VrMagBoots.StrideReach(leg, hips - deep);
            var onBall = VrMagBoots.TrailReach(leg, hips - deep, ankle, ball);
            var forwards = VrMagBoots.AheadReach(flat, onBall, VrMagBoots.StrikeReach(1f), 1f) + VrMagBoots.BehindReach(flat, onBall, 1f);
            Assert.Equal(VrMagBoots.SwingTime(1f), VrMagBoots.SwingFor(1f, forwards), 3);
            // A step of 60 cm and more.
            Assert.True(1f * (VrMagBoots.SwingTime(1f) + 0.1f) >= 0.6f);
            var backwards = VrMagBoots.AheadReach(flat, onBall, 0f, -1f) + VrMagBoots.BehindReach(flat, onBall, -1f);
            Assert.True(VrMagBoots.SwingFor(1f, backwards) >= 0.35f);
        }

        // On one knee the set-up foot shuffles after the body in small steps, a little ahead the way walked.
        [Fact]
        public void TheSetUpFootShufflesKneeling()
        {
            Assert.False(VrMagBoots.Shuffles(0.03f));
            Assert.True(VrMagBoots.Shuffles(0.08f));
            Assert.Equal(Vector3.zero, VrMagBoots.ShuffleTo(Vector3.zero, Vector3.zero));
            var to = VrMagBoots.ShuffleTo(new Vector3(1f, 0f, 2f), Vector3.forward * 0.15f);
            Assert.Equal(1f, to.x, 4);
            Assert.InRange(to.z - 2f, 0.02f, 0.06f);
            // The step lands short of where the next one starts from: no step of its own accord while standing.
            Assert.False(VrMagBoots.Shuffles((VrMagBoots.ShuffleTo(Vector3.zero, Vector3.forward * 0.15f)).magnitude));
        }

        // A foot lands half a stride ahead, or further where it reaches less than that once left behind (backwards).
        [Fact]
        public void TheFootLandsFurtherAheadWhereItReachesLessBehind()
        {
            // Forwards as before: half a stride, no further than a flat foot reaches.
            Assert.Equal(0.30f, VrMagBoots.LeadFor(0.30f, 0.35f, 0.55f), 4);
            Assert.Equal(0.35f, VrMagBoots.LeadFor(0.40f, 0.35f, 0.55f), 4);
            // Backwards: 29 cm behind is all a flat foot reaches, so 39 ahead of a stride of 68.
            Assert.Equal(0.39f, VrMagBoots.LeadFor(0.34f, 0.48f, 0.29f), 4);
            Assert.Equal(0.48f, VrMagBoots.LeadFor(0.45f, 0.48f, 0.29f), 4);
            var lead = VrMagBoots.Lead(Vector3.back * 0.97f, 0.35f, 0.48f, 0.29f);
            Assert.Equal(-0.389f, lead.z, 2);
            Assert.Equal(Vector3.zero, VrMagBoots.Lead(Vector3.zero, 0.35f, 0.48f, 0.29f));
            // The stick turned round counts as a new start; a turn to the side or letting go does not.
            Assert.True(VrMagBoots.TurnsRound(Vector3.forward, Vector3.back * 0.5f));
            Assert.False(VrMagBoots.TurnsRound(Vector3.forward, Vector3.right));
            Assert.False(VrMagBoots.TurnsRound(Vector3.forward, Vector3.zero));
            Assert.False(VrMagBoots.TurnsRound(Vector3.zero, Vector3.back));
        }

        // Switched on beside a higher part: the floor under the feet is taken, not the part's plane in the air.
        [Fact]
        public void ASurfaceBesideTheBodyIsNotTakenForTheFloor()
        {
            // Soles 5 cm above the floor; the part beside it 31 cm higher, the soles that far below its plane.
            var floor = VrMagBoots.Score(Vector3.up, Vector3.up, 0.05f, 0.2f);
            var part = VrMagBoots.Score(Vector3.up, Vector3.up, -0.31f, 0.2f);
            Assert.True(floor > part);
            // And a surface found to the side counts only where it also lies under the body.
            Assert.True(VrMagBoots.UnderTheBody(0.03f));
            Assert.True(VrMagBoots.UnderTheBody(-0.08f));
            Assert.False(VrMagBoots.UnderTheBody(-0.31f));
            Assert.False(VrMagBoots.UnderTheBody(0.2f));
        }

        // The runtime's hand joints count only where the cameras see the hand: made up from a controller they are
        // the trigger's pull and nothing else.
        [Fact]
        public void HandJointsFromTheControllerDoNotCount()
        {
            Assert.True(VrHandJoints.Counts(1));
            Assert.False(VrHandJoints.Counts(2));
            Assert.False(VrHandJoints.Counts(0));
        }

        // Nothing under the feet for a moment keeps the boots (a gap walked over); half a second lets them go, at once
        // when what they stood on is gone (review of 0.35.0).
        [Fact]
        public void TheBootsLetGoWhenTheFloorIsGone()
        {
            var since = -1f;
            Assert.False(VrMagBoots.FloorGone(false, true, ref since, 10f));
            Assert.False(VrMagBoots.FloorGone(false, true, ref since, 10.4f));
            Assert.False(VrMagBoots.FloorGone(true, true, ref since, 10.45f));
            Assert.Equal(-1f, since);
            Assert.False(VrMagBoots.FloorGone(false, true, ref since, 11f));
            Assert.True(VrMagBoots.FloorGone(false, true, ref since, 11.6f));
            since = -1f;
            Assert.True(VrMagBoots.FloorGone(true, false, ref since, 12f));
        }

        // The ship and heavy parts hold; with Keep level only what cannot move, so a part cut free lets go.
        [Fact]
        public void WithKeepLevelOnlyWhatCannotMoveHolds()
        {
            Assert.True(VrMagBoots.Holds(false, false, 0f, true));
            Assert.True(VrMagBoots.Holds(true, true, 100000f, true));
            Assert.True(VrMagBoots.Holds(true, false, 5000f, false));
            Assert.False(VrMagBoots.Holds(true, false, 5000f, true));
            Assert.False(VrMagBoots.Holds(true, false, 120f, false));
        }
    }
}
