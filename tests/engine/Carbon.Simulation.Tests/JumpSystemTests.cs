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
    public void MoveInputJump_ClearsGroundedMask_FollowsParabolicArc_AndLandsCleanly()
    {
        WorldSimulation world = new(tickRate: 30);
        Entity player = world.SpawnEntity(new Vector2(64f, 64f), radius: 8f);
        world.Entities.SetVelocity(player, new Velocity2D(0f, 0f));

        TerrainMask.IsJumping(world.Entities.GetCollider(player).Mask).Should().BeFalse();

        world.EnqueueCommand(SimulationCommand.MoveInput(player, Vector2.UnitX, MovementSystem.BaseWalkSpeed, clientTick: 1, jump: true));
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
}
