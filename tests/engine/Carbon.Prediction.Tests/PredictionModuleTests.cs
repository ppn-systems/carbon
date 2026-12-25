// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Shapes;
using Carbon.Prediction.Reconciliation;
using Carbon.Prediction.Remote;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;
using Carbon.Testing;

namespace Carbon.Prediction.Tests;

public sealed class PredictionModuleTests
{
    [Fact]
    public void ClientPredictionReconciler_WhenServerMatches_DoesNotCorrect()
    {
        WorldSimulation sim = new(tickRate: 20);
        Entity player = sim.SpawnEntity(new Vector2(10f, 0f), radius: 5f);
        sim.Entities.SetVelocity(player, new Velocity2D(0f, 0f));

        PredictionReconciler reconciler = new();
        reconciler.RecordPredictedTick(new PredictedTickRecord(1, Vector2.UnitX, 100f, new Vector2(10f, 0f), new Vector2(100f, 0f)));
        reconciler.RecordPredictedTick(new PredictedTickRecord(2, Vector2.UnitX, 100f, new Vector2(15f, 0f), new Vector2(100f, 0f)));

        sim.Entities.GetTransform(player).Position = new Vector2(15f, 0f);

        ReconciliationOutcome res = reconciler.Reconcile(1, new Vector2(10f, 0f), new Vector2(100f, 0f), sim, player);

        res.WasCorrected.Should().BeFalse();
        res.VisualErrorOffset.Should().Be(Vector2.Zero);
        reconciler.BufferedTickCount.Should().Be(1);
    }

    [Fact]
    public void ClientPredictionReconciler_WhenServerDiverges_RewindsAndReplaysRemainingTicks()
    {
        WorldSimulation sim = new(tickRate: 20); // dt = 0.05s
        Entity player = sim.SpawnEntity(new Vector2(20f, 0f), radius: 5f);
        sim.Entities.SetVelocity(player, new Velocity2D(100f, 0f));

        PredictionReconciler reconciler = new();
        reconciler.RecordPredictedTick(new PredictedTickRecord(1, Vector2.UnitX, 100f, new Vector2(10f, 0f), new Vector2(100f, 0f)));
        reconciler.RecordPredictedTick(new PredictedTickRecord(2, Vector2.UnitX, 100f, new Vector2(15f, 0f), new Vector2(100f, 0f)));
        reconciler.RecordPredictedTick(new PredictedTickRecord(3, Vector2.UnitX, 100f, new Vector2(20f, 0f), new Vector2(100f, 0f)));

        // Server reports authoritative tick 1 at X = 50 (40u discrepancy -> triggers replay of ticks 2 & 3 at 100*0.05 = +5 each => X=60)
        ReconciliationOutcome res = reconciler.Reconcile(1, new Vector2(50f, 0f), new Vector2(100f, 0f), sim, player);

        res.WasCorrected.Should().BeTrue();
        res.CorrectedPosition.X.Should().BeApproximately(60f, 0.001f);
        sim.Entities.GetTransform(player).Position.X.Should().BeApproximately(60f, 0.001f);
        res.VisualErrorOffset.X.Should().BeApproximately(-40f, 0.001f);
        reconciler.BufferedTickCount.Should().Be(2);

        Vector2 decayed = VisualErrorSmoother.Decay(res.VisualErrorOffset, deltaTime: 0.05f, smoothSpeed: 10f);
        decayed.X.Should().BeApproximately(-20f, 0.001f);
    }

    [Fact]
    public void SnapshotInterpolationBuffer_InterpolatesAndBoundsExtrapolation()
    {
        SnapshotInterpolationBuffer buffer = new(capacity: 8);
        buffer.PushSnapshot(new TransformSnapshot(1.0, new Vector2(0f, 0f), new Vector2(100f, 0f))).Should().BeTrue();
        buffer.PushSnapshot(new TransformSnapshot(0.5, new Vector2(-50f, 0f), new Vector2(100f, 0f))).Should().BeFalse("out of order");
        buffer.PushSnapshot(new TransformSnapshot(2.0, new Vector2(100f, 0f), new Vector2(100f, 0f))).Should().BeTrue();

        TransformSnapshot mid = buffer.Sample(1.25);
        mid.Position.X.Should().BeApproximately(25f, 0.001f);

        // Extrapolates at most maxExtrapolationSeconds (0.1s * 100u/s = +10u -> X=110)
        TransformSnapshot extra = buffer.Sample(2.5, maxExtrapolationSeconds: 0.1f);
        extra.Position.X.Should().BeApproximately(110f, 0.001f);

        // Shortest-arc rotation across +/- PI boundary
        SnapshotInterpolationBuffer rotBuffer = new(capacity: 4);
        rotBuffer.PushSnapshot(new TransformSnapshot(1.0, Vector2.Zero, Vector2.Zero, MathF.PI - 0.1f)).Should().BeTrue();
        rotBuffer.PushSnapshot(new TransformSnapshot(2.0, Vector2.Zero, Vector2.Zero, -MathF.PI + 0.1f)).Should().BeTrue();
        TransformSnapshot rotMid = rotBuffer.Sample(1.5);
        MathF.Abs(MathF.Abs(rotMid.Rotation) - MathF.PI).Should().BeLessThan(0.05f);

        // Smooth vertical JumpHeight interpolation across snapshots
        SnapshotInterpolationBuffer jumpBuffer = new(capacity: 4);
        jumpBuffer.PushSnapshot(new TransformSnapshot(1.0, Vector2.Zero, Vector2.Zero, JumpHeight: 10f)).Should().BeTrue();
        jumpBuffer.PushSnapshot(new TransformSnapshot(2.0, Vector2.Zero, Vector2.Zero, JumpHeight: 26f)).Should().BeTrue();
        TransformSnapshot jumpMid = jumpBuffer.Sample(1.25);
        jumpMid.JumpHeight.Should().BeApproximately(14f, 0.001f);
        jumpBuffer.Sample(2.5, maxExtrapolationSeconds: 0.1f).JumpHeight.Should().BeApproximately(26f, 0.001f);
    }

    [Fact]
    public void ClientPredictionReconciler_AabbColliderReplaysViaSharedStepSingleAgainstObstacles()
    {
        TileObstacleGrid grid = new(width: 8, height: 8, tileSize: 32f);
        grid.SetSolid(2, 1, true); // [64..96, 32..64]

        WorldSimulation sim = new(tickRate: 20)
        {
            WorldPhysics = grid
        };

        Entity player = sim.SpawnEntity(new Vector2(40f, 48f), radius: 8f);
        sim.Entities.SetCollider(player, new Collider2D(ColliderKind.Aabb, Box: Aabb2D.FromCenterSize(Vector2.Zero, new Vector2(16f, 16f))));
        sim.Entities.SetVelocity(player, new Velocity2D(200f, 0f));

        PredictionReconciler reconciler = new();
        reconciler.RecordPredictedTick(new PredictedTickRecord(1, Vector2.UnitX, 200f, new Vector2(45f, 48f), new Vector2(200f, 0f)));
        reconciler.RecordPredictedTick(new PredictedTickRecord(2, Vector2.UnitX, 200f, new Vector2(55f, 48f), new Vector2(200f, 0f)));

        // Reconcile from X=50 -> moves 10u in tick 2 against solid wall at X=64 (box half-width 8 => clamped <= 56)
        ReconciliationOutcome res = reconciler.Reconcile(1, new Vector2(50f, 48f), new Vector2(200f, 0f), sim, player);

        res.WasCorrected.Should().BeTrue();
        res.CorrectedPosition.X.Should().BeLessThanOrEqualTo(56.01f);
    }

    [Fact]
    public void ClientPredictionReconciler_MidJumpReplay_RestoresPreJumpStateInsteadOfLandingEarly()
    {
        CliffPhysicsStub cliffPhysics = new(wallX: 64f);
        WorldSimulation sim = new(tickRate: 30)
        {
            WorldPhysics = cliffPhysics,
        };

        Entity player = sim.SpawnEntity(new Vector2(57f, 48f), radius: 7f);
        sim.Entities.SetVelocity(player, new Velocity2D(0f, 0f));

        PredictionReconciler reconciler = new();
        // Record tick 1 (just before cliff), tick 2 (jump initiated while flush against wall), and tick 3 (climbing).
        JumpComponent groundedJump = default;
        uint groundedMask = uint.MaxValue;
        reconciler.RecordPredictedTick(new PredictedTickRecord(
            1, Vector2.Zero, 250f, new Vector2(57f, 48f), Vector2.Zero,
            Jump: false, HasPreJumpSnapshot: true, PreJumpState: groundedJump, PreColliderMask: groundedMask));

        reconciler.RecordPredictedTick(new PredictedTickRecord(
            2, Vector2.UnitX, 250f, new Vector2(65.33f, 48f), new Vector2(250f, 0f),
            Jump: true, HasPreJumpSnapshot: true, PreJumpState: groundedJump, PreColliderMask: groundedMask));

        JumpComponent tick2Airborne = new()
        {
            ElapsedSeconds = 1f / 30f,
            DurationSeconds = 0.46f,
            PeakHeight = 26f,
            CooldownRemaining = 0.12f,
        };
        reconciler.RecordPredictedTick(new PredictedTickRecord(
            3, Vector2.UnitX, 250f, new Vector2(73.66f, 48f), new Vector2(250f, 0f),
            Jump: false, HasPreJumpSnapshot: true, PreJumpState: tick2Airborne, PreColliderMask: groundedMask & ~TerrainMask.Grounded));

        // Simulate live client state near the very end of the jump arc; without restoring pre-tick state,
        // replay would land immediately on tick 2 and slam into the cliff wall at X = 64.
        sim.Entities.SetComponent(player, new JumpComponent
        {
            ElapsedSeconds = 0.45f,
            DurationSeconds = 0.46f,
            PeakHeight = 26f,
            CooldownRemaining = 0f,
        });
        sim.Entities.GetCollider(player) = sim.Entities.GetCollider(player) with { Mask = groundedMask & ~TerrainMask.Grounded };

        // Server acks tick 1 at X = 54 (misprediction > 2u while standing before the cliff).
        ReconciliationOutcome res = reconciler.Reconcile(1, new Vector2(54f, 48f), Vector2.Zero, sim, player, errorThreshold: 1.5f);

        res.WasCorrected.Should().BeTrue();
        res.CorrectedPosition.X.Should().BeGreaterThan(64f, "restoring pre-tick jump state lets the replayed jump cross the cliff cleanly");
    }

    private sealed class CliffPhysicsStub(float wallX) : IWorldPhysics2D
    {
        public float GetMoveSpeedMultiplier(Vector2 worldPosition) => 1f;

        public bool ResolveCircleCollision(ref Vector2 position, float radius, out Vector2 pushNormal) =>
            this.ResolveCircleCollision(ref position, radius, uint.MaxValue, out pushNormal);

        public bool ResolveCircleCollision(ref Vector2 position, float radius, uint terrainMask, out Vector2 pushNormal)
        {
            pushNormal = Vector2.Zero;
            if (!TerrainMask.IsJumping(terrainMask) && position.X + radius > wallX && position.X < wallX)
            {
                position.X = wallX - radius;
                pushNormal = -Vector2.UnitX;
                return true;
            }

            return false;
        }

        public bool ResolveAabbCollision(ref Vector2 position, in Aabb2D localBox, out Vector2 pushNormal)
        {
            pushNormal = Vector2.Zero;
            return false;
        }

        public bool Raycast(in Ray2D ray, out Carbon.Physics.Raycast.RaycastHit2D hit)
        {
            hit = default;
            return false;
        }
    }
}
