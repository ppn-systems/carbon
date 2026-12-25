// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Simulation.Tests;

public sealed class JumpSystemTests
{
    [Fact]
    public void PlayerMovementSpeed_UsesSlowerPacing()
    {
        MovementSystem.BaseWalkSpeed.Should().Be(180f);
        MovementSystem.SprintSpeed.Should().Be(300f);
        MovementSystem.SprintSpeed.Should().BeGreaterThan(MovementSystem.BaseWalkSpeed);
    }

    [Fact]
    public void MoveInputJump_ClearsGroundedMask_FollowsParabolicArc_AndLandsCleanly()
    {
        WorldSimulation world = new(tickRate: 30);
        Entity player = world.SpawnEntity(new Vector2(64f, 64f), radius: 8f);
        world.Entities.SetVelocity(player, new Velocity2D(0f, 0f));

        TerrainMask.IsJumping(world.Entities.GetCollider(player).Mask).Should().BeFalse();

        world.EnqueueCommand(SimulationCommand.MoveInput(player, Vector2.UnitX, MovementSystem.BaseWalkSpeed, jump: true));
        _ = world.Update(1.0 / 30.0);

        TerrainMask.IsJumping(world.Entities.GetCollider(player).Mask).Should().BeTrue();
        world.Entities.HasComponent<JumpComponent>(player).Should().BeTrue();
        world.Entities.GetComponent<JumpComponent>(player).IsAirborne.Should().BeTrue();
        world.Entities.GetComponent<JumpComponent>(player).VisualHeight.Should().BeGreaterThan(0f);

        float peakObserved = 0f;
        for (int i = 0; i < 20; i++)
        {
            _ = world.Update(1.0 / 30.0);
            float h = world.Entities.GetComponent<JumpComponent>(player).VisualHeight;
            if (h > peakObserved)
            {
                peakObserved = h;
            }
        }

        peakObserved.Should().BeGreaterThan(JumpSystem.DefaultPeakHeight * 0.85f);
        world.Entities.GetComponent<JumpComponent>(player).IsAirborne.Should().BeFalse();
        world.Entities.GetComponent<JumpComponent>(player).VisualHeight.Should().Be(0f);
        TerrainMask.IsJumping(world.Entities.GetCollider(player).Mask).Should().BeFalse();
    }

    [Fact]
    public void TryStartJump_PreventsDoubleJumpWhileAirborne()
    {
        WorldSimulation world = new(tickRate: 30);
        Entity actor = world.SpawnEntity(Vector2.Zero, radius: 8f);

        JumpSystem.TryStartJump(world.Entities, actor).Should().BeTrue();
        JumpSystem.TryStartJump(world.Entities, actor).Should().BeFalse();
    }

    [Fact]
    public void EvaluateArcHeight_FollowsContinuousSmoothCurve_BetweenFixedTicks()
    {
        JumpSystem.EvaluateArcHeight(0f, 26f).Should().Be(0f);
        JumpSystem.EvaluateArcHeight(0.5f, 26f).Should().BeApproximately(26f, 0.001f);
        JumpSystem.EvaluateArcHeight(1f, 26f).Should().Be(0f);

        WorldSimulation world = new(tickRate: 30);
        Entity actor = world.SpawnEntity(Vector2.Zero, radius: 8f);
        JumpSystem.TryStartJump(world.Entities, actor, durationSeconds: 0.46f, peakHeight: 26f).Should().BeTrue();
        _ = world.Update(1.0 / 30.0);

        float start = world.History.GetInterpolatedJumpHeight(actor, alpha: 0f);
        float quarter = world.History.GetInterpolatedJumpHeight(actor, alpha: 0.25f);
        float half = world.History.GetInterpolatedJumpHeight(actor, alpha: 0.5f);
        float end = world.History.GetInterpolatedJumpHeight(actor, alpha: 1f);

        quarter.Should().BeGreaterThan(start);
        half.Should().BeGreaterThan(quarter);
        end.Should().BeGreaterThan(half);
        // Sin^0.78 is concave upward-then-flat, so sub-tick midpoint rises faster than strict linear chord average
        half.Should().BeGreaterThan((start + end) * 0.5f);
    }

    [Fact]
    public void FixedTickClock_PeekStepCount_MatchesExecutedTicksWithoutMutatingAccumulator()
    {
        WorldSimulation world = new(tickRate: 30);

        // At 60 FPS (16.67ms per frame), odd frames produce 0 ticks while even frames produce 1 tick.
        const double frame60Hz = 1.0 / 60.0;
        world.Clock.PeekStepCount(frame60Hz).Should().Be(0);
        world.Update(frame60Hz).Should().Be(0);

        world.Clock.PeekStepCount(frame60Hz).Should().Be(1);
        world.Update(frame60Hz).Should().Be(1);
    }
}
