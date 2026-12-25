// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Prediction.Reconciliation;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Prediction.Tests;

/// <summary>A jump that the replay begins stays with the player after the replay.</summary>
public sealed class ReplayedJumpTests
{
    [Fact]
    public void Reconcile_AReplayedJumpOfAPlayerWhoNeverJumped_KeepsTheJump()
    {
        WorldSimulation world = new(tickRate: 30);
        Entity player = world.SpawnEntity(Vector2.Zero, radius: 7f);
        world.Entities.SetVelocity(player, new Velocity2D(0f, 0f, 5f));
        PredictionReconciler reconciler = new();
        reconciler.RecordPredictedTick(new PredictedTickRecord(1, Vector2.Zero, 0f, Vector2.Zero, Vector2.Zero));
        reconciler.RecordPredictedTick(new PredictedTickRecord(2, Vector2.UnitX, 60f, Vector2.Zero, Vector2.Zero, Jump: true));

        ReconciliationOutcome outcome = reconciler.Reconcile(1, new Vector2(50f, 0f), Vector2.Zero, world, player);

        outcome.WasCorrected.Should().BeTrue();
        world.Entities.HasComponent<JumpComponent>(player).Should().BeTrue();
        world.Entities.GetComponent<JumpComponent>(player).IsAirborne.Should().BeTrue();
    }
}
