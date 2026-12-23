// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Prediction.Reconciliation;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Prediction.Tests;

/// <summary>ADR-105 D4: a tick replays with its mount, and a throw learned late applies to every unacknowledged tick.</summary>
public sealed class MountPredictionTests
{
    [Fact]
    public void Reconcile_ReplaysTheMountedTicksAtTheMountsSpeed_AndAsWalkingOnceThrown()
    {
        Replay(unsaddled: false).Should().BeApproximately(-50f + (2f * 6f * 2f), 0.01f);
        Replay(unsaddled: true).Should().BeApproximately(-50f + (2f * 6f), 0.01f);
    }

    [Fact]
    public void Reconcile_OnceTheThrowEnds_ReplaysSprintingTicksAtTheRidingWalkSpeed()
    {
        // Thrown and running with sprint held: the server rides those inputs once the status is over, and a rider cannot sprint.
        PredictionReconciler reconciler = new();
        for (uint tick = 1U; tick <= 3U; tick++)
        {
            reconciler.RecordPredictedTick(new PredictedTickRecord(
                tick, Vector2.UnitX, 300f, Vector2.Zero, Vector2.Zero, RideSpeed: 333f, Unsaddled: true));
        }

        WorldSimulation sim = new(tickRate: 30);
        Entity player = sim.SpawnEntity(Vector2.Zero, radius: 7f);
        sim.Entities.SetVelocity(player, new Velocity2D(0f, 0f, 5f));
        reconciler.SetUnsaddled(false);

        float x = reconciler.Reconcile(1U, new Vector2(-50f, 0f), Vector2.Zero, sim, player).CorrectedPosition.X;

        x.Should().BeApproximately(-50f + (2f * 333f / 30f), 0.01f);
    }

    [Fact]
    public void SetUnsaddled_AllocatesNothing()
    {
        PredictionReconciler reconciler = Recorded();
        reconciler.SetUnsaddled(false);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            reconciler.SetUnsaddled((i & 1) == 0);
        }

        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0L);
    }

    private static PredictionReconciler Recorded()
    {
        PredictionReconciler reconciler = new();
        for (uint tick = 1U; tick <= 3U; tick++)
        {
            reconciler.RecordPredictedTick(new PredictedTickRecord(tick, Vector2.UnitX, 180f, Vector2.Zero, Vector2.Zero, RideSpeed: 360f));
        }

        return reconciler;
    }

    private static float Replay(bool unsaddled)
    {
        WorldSimulation sim = new(tickRate: 30);
        Entity player = sim.SpawnEntity(Vector2.Zero, radius: 7f);
        sim.Entities.SetVelocity(player, new Velocity2D(0f, 0f, 5f));
        PredictionReconciler reconciler = Recorded();
        reconciler.SetUnsaddled(unsaddled);
        return reconciler.Reconcile(1U, new Vector2(-50f, 0f), Vector2.Zero, sim, player).CorrectedPosition.X;
    }
}
