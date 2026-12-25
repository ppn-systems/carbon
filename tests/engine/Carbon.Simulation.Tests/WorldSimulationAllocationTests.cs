// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Simulation.Tests;

/// <summary>
/// AGENTS.md rule 4: <see cref="WorldSimulation.Update"/> runs once per frame on the desktop client
/// (<c>MultiplayerSession</c>), so the frame path into the fixed tick must not allocate (audit round 3, ALLOC-10).
/// </summary>
public sealed class WorldSimulationAllocationTests
{
    [Fact]
    public void Update_EveryFrameWithAMovingEntity_AllocatesNothing()
    {
        WorldSimulation world = new(tickRate: 30);
        Entity mover = world.SpawnEntity(Vector2.Zero, radius: 8f);
        world.Entities.SetVelocity(mover, new Velocity2D(new Vector2(10f, 0f)));

        // One fixed tick per frame, so every measured frame enters the tick.
        AllocationResult window = AllocationProbe.Measure(300, warmupIterations: 60, i => _ = world.Update(1.0 / 30.0));

        window.Bytes.Should().Be(0, $"a frame that runs the fixed tick allocates nothing ({window})");
        world.Entities.GetTransform(mover).Position.X.Should().BeGreaterThan(100f, "the measured frames ran fixed ticks that moved the entity");
    }

    [Fact]
    public void Update_EveryFrameWithBodiesThatCollide_AllocatesNothing()
    {
        TileObstacleGrid walls = new(20, 20, 32f);
        walls.SetSolid(6, 3, true);
        WorldSimulation world = new(tickRate: 30) { WorldPhysics = walls };
        Entity[] bodies = new Entity[40];
        for (int i = 0; i < bodies.Length; i++)
        {
            bodies[i] = world.SpawnEntity(new Vector2(100f + (i % 8 * 9f), 90f + (i / 8 * 9f)), radius: 8f);
            world.Entities.SetVelocity(bodies[i], new Velocity2D(0f, 0f));
        }

        // The crowd presses into itself from both sides, so every measured frame separates bodies.
        Vector2 middle = new(130f, 108f);
        AllocationResult window = AllocationProbe.Measure(300, warmupIterations: 600, _ =>
        {
            for (int i = 0; i < bodies.Length; i++)
            {
                world.SetLinearVelocity(bodies[i], middle - world.Entities.GetTransform(bodies[i]).Position);
            }

            _ = world.Update(1.0 / 30.0);
        });

        window.Bytes.Should().Be(0, $"a tick that separates bodies allocates nothing ({window})");
        float apart = Vector2.Distance(world.Entities.GetTransform(bodies[0]).Position, world.Entities.GetTransform(bodies[1]).Position);
        apart.Should().BeInRange(1f, 40f, "the bodies are still pressed together and pushed apart");
    }
}
