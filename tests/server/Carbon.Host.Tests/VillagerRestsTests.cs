// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Systems;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Actors;
using Carbon.Contracts.Entities;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Villagers rest between their steps (prompt 293).</summary>
public sealed class VillagerRestsTests
{
    private const int TickRate = 30;

    [Fact]
    public void A_villager_rests_between_five_and_twelve_seconds()
    {
        ChunkWorld2D chunks = new(new ProceduralWorldGenerator(1337UL), 32f, 0.0008f);
        WorldSimulation simulation = new(TickRate) { WorldPhysics = chunks };
        simulation.RegisterSystem(new AiBehaviorSystem(new UnhinderedBody()));
        Dictionary<ulong, NpcActorProfile> actors = [];
        VillagerSpawner spawner = new(
            simulation, actors, new NetworkIds(100UL), NpcCatalog.Embedded, new VillagerRest(simulation, chunks, 32f), 32f,
            new VillagerBody(7f, 4U, TickRate));
        Vector2 home = chunks.SpawnWorldPosition;
        chunks.UpdateAroundPosition(home, chunkRadius: 2, evictionRadius: 8);
        _ = spawner.Spawn(new NpcActorProfile(EntityKind.Npc, 1, "Villager", 1, home, 100f, 70f, 7f, 0f, 0U, PatrolRadius: 64f));
        simulation.TryGetEntityByNetworkId(actors.Keys.Single(), out Entity villager).Should().BeTrue();
        simulation.Entities.GetComponent<AiBrainComponent>(villager).Pause.Should().Be(new PatrolPause(150U, 360U));

        List<int> rests = [];
        int still = 0;
        bool walked = false;
        for (ulong tick = 1; tick <= 30UL * 60UL * 10UL; tick++)
        {
            simulation.Tick(new FixedTickArgs(tick, 1f / TickRate, tick / (double)TickRate));
            if (simulation.Entities.GetVelocity(villager).Linear.LengthSquared() > 0f)
            {
                // The first rest began before the run.
                if (walked && still > 0)
                {
                    rests.Add(still);
                }

                walked = true;
                still = 0;
            }
            else
            {
                still++;
            }
        }

        rests.Count.Should().BeGreaterThan(20);
        // The tick it arrives on and the tick it sets off on stand beside the rest itself.
        rests.Should().OnlyContain(rest => rest >= 5 * TickRate && rest <= (12 * TickRate) + 2);
        (rests.Max() - rests.Min()).Should().BeGreaterThan(3 * TickRate, "each rest is drawn anew");
    }

    [Fact]
    public void A_patroller_given_no_range_stops_for_twenty_ticks()
    {
        for (ulong tick = 0; tick < 200UL; tick++)
        {
            default(PatrolPause).TicksFor(tick, (int)tick % 7).Should().Be(20U);
        }
    }

    private sealed class UnhinderedBody : IAiBody
    {
        public bool IsHeld(EntityRegistry entities, Entity actor) => false;

        public bool IsWindingUp(EntityRegistry entities, Entity actor) => false;

        public float MoveSpeedScale(EntityRegistry entities, Entity actor) => 1f;

        public void StartFleeing(WorldSimulation world, Entity actor)
        {
        }
    }
}
