// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.AI.Components;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Arenas;
using Carbon.Contracts.Entities.Presence;
using Carbon.Maps.Tower;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Climber = Carbon.Host.Tests.TowerWorldFixture.Climber;

namespace Carbon.Host.Tests;

/// <summary>ADR-134 on the wire and in the arena: who sees a birth is told so, exactly as long as the monster arrives.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class MonsterArrivalWorldTests
{
    private const float Tile = 32f;

    [Fact]
    public async Task Wave_OfTheTower_CarriesTheBitFromItsSpawnToTheTickItsArrivalEnds()
    {
        using TowerWorldFixture f = new();
        Climber climber = f.Join();
        await f.EnterAsync(climber);
        f.Step(1);
        WorldSimulation simulation = f.Tower.Simulation;
        (Entity Entity, ulong NetworkId, NpcActorProfile Profile, Vector2 Position)[] wave = [.. f.Monsters()];
        wave.Should().NotBeEmpty();
        Dictionary<ulong, ushort> spawned = f.Sink.Spawns
            .Where(x => x.ConnectionId == climber.Connection && x.Snapshot.Kind == EntityKind.Monster)
            .ToDictionary(x => x.Snapshot.NetworkId, x => x.Snapshot.VisualEffects);

        foreach ((_, ulong networkId, _, _) in wave)
        {
            Carries(spawned[networkId]).Should().BeTrue("the climber sees this birth");
        }

        int ended = 0;
        for (int tick = 0; tick < 60 && ended < wave.Length; tick++)
        {
            f.Step(1);
            ended = 0;
            foreach ((Entity entity, ulong networkId, _, _) in wave)
            {
                bool arriving = simulation.Entities.GetComponent<AiBrainComponent>(entity).State == AiState.Arriving;
                ushort told = f.Sink.LastVisualEffects.TryGetValue(networkId, out ushort delta) ? delta : spawned[networkId];
                Carries(told).Should().Be(arriving, "the bit lasts as long as the state (tick {0})", tick);
                ended += arriving ? 0 : 1;
            }
        }

        ended.Should().Be(wave.Length);
    }

    [Fact]
    public void Monsters_OfTheOpenWorld_NeverCarryTheBit()
    {
        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = TestWorld.Create(sink, d => d);
        List<EntitySpawnSnapshot> monsters = [];
        for (int probe = 1; probe <= 12 && monsters.Count == 0; probe++)
        {
            CharacterRecord scout = new(
                Guid.NewGuid(), Guid.NewGuid(), "Scout", 1, default, ((probe * 32) + 16) * Tile, 16f * Tile, 100f, 100f, 2, [], ManualClock.DefaultStart);
            _ = world.TryEnterWorld(700UL + (ulong)probe, scout);
            world.StepFixedTick();
            monsters = [.. sink.Spawns.Select(x => x.Snapshot).Where(x => x.Kind == EntityKind.Monster)];
        }

        monsters.Should().NotBeEmpty("the wilderness holds monsters");
        monsters.Should().OnlyContain(x => !Carries(x.VisualEffects), "nobody sees the spawner place them");
    }

    [Fact]
    public async Task Boss_OfAnArena_IsBornFourTilesFromEverybody()
    {
        using TowerWorldFixture f = new();
        Climber climber = f.Join();
        await f.EnterAsync(climber);
        WorldSimulation simulation = f.Tower.Simulation;
        Entity player = f.State(climber).Entity;
        Vector2 at = f.Position(climber);
        TowerArenaLayout.TryGetArena((int)(at.X / Tile), (int)(at.Y / Tile), out int arena).Should().BeTrue();
        (int originX, int originY) = TowerArenaLayout.GetOrigin(arena);
        (int column, int row) = ArenaPlaces.BossPlace(0);
        Vector2 firstPlace = new Vector2(originX + column + 0.5f, originY + row + 0.5f) * Tile;
        simulation.Entities.SetTransform(player, simulation.Entities.GetTransform(player) with { Position = firstPlace });
        HashSet<ulong> before = [.. f.Monsters().Select(m => m.NetworkId)];

        ArenaMonsters monsters = WorldProbe.ArenaMonsters(f.Tower);
        lock (WorldProbe.Gate(f.Tower))
        {
            monsters.SpawnMonster(new WaveMonster("gnoll_warchief", 60, MonsterRank.Boss), originX, originY, 0);
            WorldProbe.BindSpawned(f.Tower);
        }

        Vector2 boss = f.Monsters().Single(m => !before.Contains(m.NetworkId)).Position;
        Vector2.Distance(boss, firstPlace).Should().BeGreaterThanOrEqualTo(ArenaPlaces.BossClearanceTiles * Tile);
    }

    private static bool Carries(ushort visualEffects) => ((ActorVisualEffectMask)visualEffects).HasFlag(ActorVisualEffectMask.Arriving);
}
