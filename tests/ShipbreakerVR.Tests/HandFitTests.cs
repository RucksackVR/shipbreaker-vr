using UnityEngine;
using Xunit;

namespace ShipbreakerVR.Tests
{
    // The hands' place against the controllers (VrHandFit).
    public class HandFitTests
    {
        private static Quaternion Turn(float degrees, float x, float y, float z)
        {
            var half = degrees * Mathf.Deg2Rad * 0.5f;
            var s = Mathf.Sin(half);
            return new Quaternion(x * s, y * s, z * s, Mathf.Cos(half));
        }

        private static void Same(Vector3 a, Vector3 b) => Assert.True((a - b).magnitude < 1e-4f, $"{a.x} {a.y} {a.z} / {b.x} {b.y} {b.z}");
        private static void Same(Quaternion a, Quaternion b) => Assert.True(Mathf.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w) > 0.99999f);

        // The hand held still comes out where it was, wherever the controller goes.
        [Fact]
        public void TheHandStaysWhileTheControllerMoves()
        {
            var hand = new Vector3(0.2f, 1.1f, 0.4f);
            var handTurn = Turn(35f, 0f, 1f, 0f);
            var controller = new Vector3(0.25f, 1.07f, 0.42f);
            var controllerTurn = Turn(-20f, 1f, 0f, 0f);
            VrHandFit.Against(controller, controllerTurn, hand, handTurn, out var at, out var turn);
            var position = controller;
            var rotation = controllerTurn;
            VrHandFit.Carry(controller, controllerTurn, at, turn, ref position, ref rotation);
            Same(hand, position);
            Same(handTurn, rotation);
        }

        // Aim and grip stay to each other as they were: a tool keeps its place in the hand.
        [Fact]
        public void EveryPoseMovesAsOnePiece()
        {
            var grip = new Vector3(0.1f, 1f, 0.3f);
            var gripTurn = Turn(50f, 0f, 0f, 1f);
            var aimAt = grip + new Vector3(0.01f, 0.03f, 0.05f);
            var aim = gripTurn * Turn(60f, 1f, 0f, 0f);
            VrHandFit.Against(grip, gripTurn, aimAt, aim, out var before, out var beforeTurn);
            var movedAt = grip;
            var moved = gripTurn;
            var at = new Vector3(0.02f, -0.01f, 0.03f);
            var turn = Turn(15f, 0f, 1f, 0f);
            VrHandFit.Carry(grip, gripTurn, at, turn, ref movedAt, ref moved);
            VrHandFit.Carry(grip, gripTurn, at, turn, ref aimAt, ref aim);
            VrHandFit.Against(movedAt, moved, aimAt, aim, out var after, out var afterTurn);
            Same(before, after);
            Same(beforeTurn, afterTurn);
        }

        [Fact]
        public void WhatIsStoredStaysWithinReach()
        {
            var at = new Vector3(0f, 0.6f, 0f);
            var turn = Turn(150f, 0f, 1f, 0f);
            VrHandFit.Within(ref at, ref turn);
            Same(new Vector3(0f, VrHandFit.Furthest, 0f), at);
            Same(Turn(VrHandFit.MostTurned, 0f, 1f, 0f), turn);
            at = new Vector3(0.01f, 0f, 0.02f);
            turn = Turn(-30f, 1f, 0f, 0f);
            VrHandFit.Within(ref at, ref turn);
            Same(new Vector3(0.01f, 0f, 0.02f), at);
            Same(Turn(-30f, 1f, 0f, 0f), turn);
        }
    }
}
