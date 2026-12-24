// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Monsters;
using Carbon.Combat.Attacks;
using Carbon.Creatures;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Items.Tower;
using Carbon.Maps.Tower;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;
using Climber = Carbon.Host.Tests.TowerWorldFixture.Climber;

namespace Carbon.Host.Tests;

/// <summary>The bosses of the rift and tower bands fight inside a closed arena, and what they call belongs to it.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class ArenaBossTests
{
    private const float Tile = 32f;

    private static readonly int[] s_firstTiersOfBands = [1, 6, 11, 16];

    [Fact]
    public void Bands_NameDistinctBosses_InTheRiftAndInTheTower()
    {
        string[] rift = [.. s_firstTiersOfBands.Select(tier => RiftWorldFixture.Economy.Rift!.GetBand(tier).Boss)];
        string[] tower = [.. TowerWorldFixture.Economy.Tower!.Bands.Select(band => band.Boss)];

        rift.Should().OnlyHaveUniqueItems();
        tower.Should().OnlyHaveUniqueItems();
        rift.Concat(tower).Should().NotContain("abyss_leviathan", "it is a water boss");
    }

    [Theory]
    [InlineData("gnoll_warchief")]
    [InlineData("glacial_titan")]
    [InlineData("elder_rootwarden")]
    [InlineData("crimson_overlord")]
    [InlineData("slime_king")]
    [InlineData("orc_warlord")]
    [InlineData("tidecaller_hydra")]
    [InlineData("mire_matriarch")]
    [InlineData("tempest_roc")]
    [InlineData("crypt_warden")]
    public async Task Boss_InAnArena_ReachesThePlayer_StaysInsideAndCanBeKilled(string bossId)
    {
        using TowerWorldFixture f = new();
        Climber climber = f.Join();
        await f.EnterAsync(climber);
        (ulong networkId, Entity boss) = SpawnBoss(f, climber, bossId);
        WorldSimulation simulation = Simulation(f.Tower);
        int arena = ArenaOf(simulation.Entities.GetTransform(boss).Position);
        (int originX, int originY) = TowerArenaLayout.GetOrigin(arena);
        MonsterDefinition definition = Catalog(f.Tower).GetDefinition(Catalog(f.Tower).GetIndex(bossId));
        bool leaps = definition.Attacks.Any(a => a.Kind == AttackKind.Leap);

        // The player stands in one corner after another, so the boss has to cross the room.
        Vector2[] corners = [new(1.5f, 1.5f), new(18.5f, 18.5f), new(18.5f, 1.5f), new(1.5f, 18.5f), new(10.5f, 18.5f)];
        float closest = float.MaxValue;
        bool leapt = false;
        for (int tick = 0; tick < 600; tick++)
        {
            Entity player = f.State(climber).Entity;
            if (tick % 120 == 0)
            {
                Vector2 corner = corners[tick / 120 % corners.Length];
                Move(simulation, player, new Vector2((originX + corner.X) * Tile, (originY + corner.Y) * Tile));
            }

            simulation.Entities.SetHealth(player, new HealthComponent(1_000_000f, 1_000_000f));
            f.Step(1);
            Vector2 position = simulation.Entities.GetTransform(boss).Position;
            ArenaOf(position).Should().Be(arena, "a boss never leaves its arena, leaping included (tick {0}, at {1})", tick, position);
            closest = MathF.Min(closest, Vector2.Distance(position, simulation.Entities.GetTransform(player).Position));
            leapt |= simulation.Entities.TryGetComponent(boss, out AttackStateComponent attack) &&
                     attack.Kind == AttackKind.Leap && attack.Phase == AttackPhase.Travel;
        }

        closest.Should().BeLessThan(3f * Tile, "the boss has to reach the player");
        leapt.Should().Be(leaps, "a boss with a leap has to use it for the room to be tested");

        // One hit left: the player's own attack has to land and take it.
        for (int tick = 0; tick < 240 && Actors(f.Tower).ContainsKey(networkId); tick++)
        {
            Vector2 at = simulation.Entities.GetTransform(boss).Position;
            Move(simulation, f.State(climber).Entity, at - new Vector2(Tile, 0f));
            simulation.Entities.SetHealth(f.State(climber).Entity, new HealthComponent(1_000_000f, 1_000_000f));
            simulation.Entities.SetHealth(boss, new HealthComponent(0.01f, simulation.Entities.GetHealth(boss).Max));
            _ = f.Tower.EnqueueAttackInput(climber.Connection, networkId, at, 0);
            f.Step(1);
        }

        Actors(f.Tower).Should().NotContainKey(networkId, "the boss can be killed");
    }

    [Theory]
    [InlineData(5, "slime_king")]
    [InlineData(15, "tidecaller_hydra")]
    public async Task Summons_InAnArena_CarryTheCallersLevel_AndTheFloorStaysUntilTheyDie(int floor, string bossId)
    {
        using TowerWorldFixture f = new();
        Climber climber = f.Join();
        await f.Store.SaveHighestFloorAsync(climber.Record.Id, floor - TowerRules.MilestoneFloors);
        await f.EnterAsync(climber, floor - TowerRules.MilestoneFloors + 1);
        for (int i = 1; i < TowerRules.MilestoneFloors; i++)
        {
            f.ClimbOneFloor();
        }

        WorldSimulation simulation = Simulation(f.Tower);
        (Entity Entity, ulong NetworkId, NpcActorProfile Profile, Vector2 Position) boss = f.Monsters().Single(m => Catalog(f.Tower).GetDefinition(simulation.Entities.GetComponent<MonsterComponent>(m.Entity).MonsterIndex).Id == bossId);
        int level = TowerWorldFixture.Economy.Tower!.GetLevel(floor);
        boss.Profile.Level.Should().Be((ushort)level);
        HashSet<ulong> before = [.. f.Monsters().Select(m => m.NetworkId)];

        Call(f.Tower, boss.Entity);

        List<(Entity Entity, ulong NetworkId, NpcActorProfile Profile, Vector2 Position)> called = [.. f.Monsters().Where(m => !before.Contains(m.NetworkId))];
        called.Should().NotBeEmpty("the boss calls minions");
        MonsterCatalog catalog = Catalog(f.Tower);
        foreach ((Entity Entity, ulong NetworkId, NpcActorProfile Profile, Vector2 Position) minion in called)
        {
            MonsterDefinition def = catalog.GetDefinition(simulation.Entities.GetComponent<MonsterComponent>(minion.Entity).MonsterIndex);
            float expected = ArenaGrounds.StatsAt(def, Systems(f.Tower).Spawner.Scaling.Config.StatCurves, level).MaxHealth;
            minion.Profile.Level.Should().Be((ushort)level);
            simulation.Entities.GetHealth(minion.Entity).Max.Should().BeApproximately(expected, 0.01f);
            simulation.Entities.GetComponent<AiBrainComponent>(minion.Entity).LeashRadius
                .Should().Be(TowerArenaLayout.ArenaSize * Tile * 1.5f);
        }

        // Everything but the minions falls: the floor is not clear.
        foreach ((Entity Entity, ulong NetworkId, NpcActorProfile Profile, Vector2 Position) monster in f.Monsters().Where(m => before.Contains(m.NetworkId)))
        {
            simulation.DespawnEntity(monster.Entity);
        }

        f.Step(2);
        f.LastStatus(climber).Floor.Should().Be((byte)floor);
        f.LastStatus(climber).Phase.Should().Be(Carbon.Contracts.Items.TowerPhase.Fighting);
        f.LastStatus(climber).MonstersLeft.Should().Be((byte)called.Count);
    }

    [Fact]
    public async Task Summons_InAnArena_JoinTheirCallersFight()
    {
        using TowerWorldFixture f = new();
        Climber climber = f.Join();
        await f.EnterAsync(climber);
        (_, Entity boss) = SpawnBoss(f, climber, "slime_king");
        WorldSimulation simulation = Simulation(f.Tower);
        Entity player = f.State(climber).Entity;
        AiBrainComponent brain = simulation.Entities.GetComponent<AiBrainComponent>(boss);
        simulation.Entities.SetComponent(boss, brain with { State = AiState.Chase, TargetEntity = player });
        HashSet<ulong> before = [.. f.Monsters().Select(m => m.NetworkId)];

        Call(f.Tower, boss);

        Entity[] called = [.. f.Monsters().Where(m => !before.Contains(m.NetworkId)).Select(m => m.Entity)];
        called.Should().NotBeEmpty("the boss calls minions");
        foreach (Entity minion in called)
        {
            simulation.Entities.GetComponent<AiBrainComponent>(minion).TargetEntity.Should().Be(player);
            simulation.Entities.GetAttachmentStore<ThreatTable>().TryGet(minion, out ThreatTable? threats).Should().BeTrue();
            threats!.GetThreat(player).Should().BeGreaterThan(0f);
        }
    }

    private static (ulong NetworkId, Entity Entity) SpawnBoss(TowerWorldFixture f, Climber climber, string bossId)
    {
        WorldSimulation simulation = Simulation(f.Tower);
        int arena = ArenaOf(f.Position(climber));
        (int x, int y) = TowerArenaLayout.GetSpawnTile(arena, 2);
        ArenaGrounds grounds = (ArenaGrounds)Field(f.Tower, "_arenas");
        HashSet<ulong> before = [.. f.Monsters().Select(m => m.NetworkId)];
        lock (Field(f.Tower, "_gate"))
        {
            grounds.SpawnMonster(bossId, 60, MonsterRank.Boss, new Vector2((x + 0.5f) * Tile, (y + 0.5f) * Tile));
            grounds.BindSpawned();
        }

        (Entity Entity, ulong NetworkId, NpcActorProfile Profile, Vector2 Position) boss = f.Monsters().Single(m => !before.Contains(m.NetworkId));
        foreach ((Entity Entity, ulong NetworkId, NpcActorProfile Profile, Vector2 Position) monster in f.Monsters().Where(m => m.NetworkId != boss.NetworkId))
        {
            simulation.DespawnEntity(monster.Entity);
        }

        return (boss.NetworkId, boss.Entity);
    }

    // Publishes what a summoning attack publishes and runs the step that answers it.
    private static void Call(AuthoritativeWorld world, Entity boss)
    {
        WorldSimulation simulation = Simulation(world);
        MonsterCatalog catalog = Catalog(world);
        catalog.GetAttackProfileRange(simulation.Entities.GetComponent<MonsterComponent>(boss).MonsterIndex, out ushort first, out int count);
        for (ushort profile = first; profile < first + count; profile++)
        {
            if (catalog.TryGetAttackProfileDefinition(profile, out AttackProfileDefinition? definition) && definition!.SummonCount > 0)
            {
                MonsterSpawnService spawns = (MonsterSpawnService)Field(world, "_monsterSpawns");
                lock (Field(world, "_gate"))
                {
                    simulation.ClearEvents<AttackUtilityEvent>();
                    simulation.PublishEvent(new AttackUtilityEvent(boss, profile, 0f, definition.SummonCount));
                    spawns.ProcessAttackUtilities();
                    spawns.BindSpawned();
                    simulation.ClearEvents<AttackUtilityEvent>();
                }

                return;
            }
        }

        throw new InvalidOperationException("The boss has no summoning attack.");
    }

    private static int ArenaOf(Vector2 position) =>
        TowerArenaLayout.TryGetArena((int)MathF.Floor(position.X / Tile), (int)MathF.Floor(position.Y / Tile), out int arena) ? arena : -1;

    private static void Move(WorldSimulation simulation, Entity entity, Vector2 position) =>
        simulation.Entities.SetTransform(entity, simulation.Entities.GetTransform(entity) with { Position = position });

    private static object Field(AuthoritativeWorld world, string name) =>
        typeof(AuthoritativeWorld).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    private static WorldSimulation Simulation(AuthoritativeWorld world) => (WorldSimulation)Field(world, "_simulation");

    private static MonsterCatalog Catalog(AuthoritativeWorld world) => (MonsterCatalog)Field(world, "_creatureCatalog");

    private static CreatureSystems Systems(AuthoritativeWorld world) => (CreatureSystems)Field(world, "_creatures");

    private static Dictionary<ulong, NpcActorProfile> Actors(AuthoritativeWorld world) => (Dictionary<ulong, NpcActorProfile>)Field(world, "_actorsByNetworkId");
}
