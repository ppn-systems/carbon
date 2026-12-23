// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Prediction.Reconciliation;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Prediction.Tests;

/// <summary>ADR-094: the hull speed is replayed with its tick, and ends where the water stops floating a boat.</summary>
public sealed class BoatPredictionTests
{
    [Fact]
    public void Reconcile_ReplaysEachTickWithTheBoatItWasHeldOn()
    {
        WorldSimulation sim = new(tickRate: 30) { WorldPhysics = new Coast() };
        Entity player = sim.SpawnEntity(Vector2.Zero, radius: 7f);
        sim.Entities.SetVelocity(player, new Velocity2D(0f, 0f, 5f));
        PredictionReconciler reconciler = new();
        reconciler.RecordPredictedTick(new PredictedTickRecord(1U, Vector2.UnitX, 180f, Vector2.Zero, Vector2.Zero));
        reconciler.RecordPredictedTick(new PredictedTickRecord(2U, Vector2.UnitX, 180f, Vector2.Zero, Vector2.Zero, HullSpeed: 1.6f));
        reconciler.RecordPredictedTick(new PredictedTickRecord(3U, Vector2.UnitX, 180f, Vector2.Zero, Vector2.Zero));

        ReconciliationOutcome outcome = reconciler.Reconcile(1U, new Vector2(-50f, 0f), Vector2.Zero, sim, player);

        // One tick at the boat's 1.6, one at the water's 0.5.
        outcome.CorrectedPosition.X.Should().BeApproximately(-50f + (180f / 30f * 1.6f) + (180f / 30f * 0.5f), 0.01f);
    }

    [Fact]
    public void StepSingle_ACoastingBoatThatReachesTheShore_KeepsNoSpeed()
    {
        Coast coast = new();
        Vector2 position = new(99f, 0f);
        Vector2 velocity = new(288f, 0f);

        _ = MovementSystem.StepSingle(ref position, ref velocity, 5f, default, hasCollider: false, 1f / 30f, coast, afloat: true);

        coast.FloatsHull(position).Should().BeFalse();
        velocity.Should().Be(Vector2.Zero);
    }

    // Water west of x = 100, shore east of it.
    private sealed class Coast : IWorldPhysics2D
    {
        public float GetMoveSpeedMultiplier(Vector2 worldPosition) => 0.5f;

        public bool FloatsHull(Vector2 worldPosition) => worldPosition.X < 100f;

        public bool ResolveCircleCollision(ref Vector2 position, float radius, out Vector2 pushNormal)
        {
            pushNormal = Vector2.Zero;
            return false;
        }

        public bool Raycast(in Carbon.Physics.Shapes.Ray2D ray, out Carbon.Physics.Raycast.RaycastHit2D hit)
        {
            hit = default;
            return false;
        }

        public bool ResolveAabbCollision(ref Vector2 position, in Carbon.Physics.Shapes.Aabb2D localBox, out Vector2 pushNormal)
        {
            pushNormal = Vector2.Zero;
            return false;
        }
    }
}
