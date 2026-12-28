// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning;
using Carbon.Economy.Rules;
using Carbon.Host.Composition;
using Carbon.Host.Configuration;
using Carbon.Infrastructure.Config;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What a harsher world changes of a monster, and what a kill pays under the rules of a world (ADR-202 D3, D4).</summary>
public sealed class WorldRulesKillTests
{
    private const ulong Conn = 202UL;

    /// <summary>Hotbar slot of the starter sword.</summary>
    private const byte SwordSlot = 2;

    [Fact]
    public void Kill_InAHarshWorld_IsOfATougherMonsterAndPaysTheSame()
    {
        Fight usual = Kill(WorldRules.Standard);
        Fight harsh = Kill(new WorldRules { Difficulty = Difficulty.Harsh });

        harsh.Health.Should().BeApproximately(usual.Health * 1.3f, usual.Health * 1e-4f);
        harsh.Damage.Should().BeApproximately(usual.Damage * 1.35f, usual.Damage * 1e-4f);
        usual.Paid.Should().BeGreaterThan(0UL);
        harsh.Paid.Should().Be(usual.Paid);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void Kill_AtAPowerRate_PaysThatManyTimesOnce(int rate)
    {
        Fight usual = Kill(WorldRules.Standard);
        Fight faster = Kill(new WorldRules { PowerRate = rate });

        faster.Paid.Should().Be(usual.Paid * (ulong)rate);
    }

    private static Fight Kill(WorldRules rules)
    {
        GameConfigStore config = GameConfigStore.Load(
            RepositoryPaths.ConfigDirectory, ContentStep.ServerOnlyDocuments,
            rewrite: documents => RuledDocuments.Apply(rules, documents));
        ServerGameConfig data = ServerGameConfig.Load(config.Catalog);
        CreatureContent creatures = ServerGameConfig.LoadCreatures(config.Catalog);
        creatures.Spawning.PlayerBudget = 0;
        AuthoritativeWorld world = TestWorld.Create(new TestSinks(), d => d with
        {
            Rules = rules,
            Creatures = creatures,
            Progression = data.Progression,
            Economy = data.Economy,
            Entropy = TestGameplayEntropy.Create(4UL),
        });
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        StarterGameCatalog.GrantStarterLoadout(bag);
        world.TryEnterWorld(Conn, new CharacterRecord(
            Guid.Parse("00000000-0000-0000-0000-000000000001"), Guid.Parse("00000000-0000-0000-0000-000000000002"), "Hunter", 100UL, default,
            spawn.X, spawn.Y, 100f, 100f, 0, InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch,
            Flags: CharacterTraits.StarterLoadoutGranted)).Status.Should().Be(OpStatus.Ok);
        world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();

        MonsterCatalog catalog = WorldProbe.Creatures(world);
        catalog.TryGetIndex("death_knight", out ushort index).Should().BeTrue();
        Vector2 at = world.Simulation.Entities.GetTransform(hero!.Entity).Position + new Vector2(14f, 0f);
        Entity monster;
        lock (WorldProbe.Gate(world))
        {
            MonsterBirth birth = new(
                index, at, WorldProbe.CreatureSystemsOf(world).Spawner.Scaling.Compute(0f, false, catalog.GetDefinition(index), false),
                WorldLayers.Monster, WorldLayers.Player)
            {
                Rank = MonsterRank.Normal,
            };
            monster = MonsterFactory.Spawn(world.Simulation, catalog, in birth);
            WorldProbe.BindSpawned(world);
        }

        ulong id = world.Simulation.Entities.GetComponent<NetworkIdentity>(monster).NetworkId;
        NpcActorProfile profile = WorldProbe.Actors(world)[id];
        float health = world.Simulation.Entities.GetHealth(monster).Max;
        world.Simulation.Entities.SetHealth(monster, new HealthComponent(1f, health));
        ulong before = hero.Power;
        _ = world.EnqueueAttackInput(Conn, id, at, SwordSlot);
        world.StepFixedTick();

        world.Simulation.Entities.IsAlive(monster).Should().BeFalse("the sword takes the last point of health");
        return new Fight(health, profile.AttackDamage, hero.Power - before);
    }

    private readonly record struct Fight(float Health, float Damage, ulong Paid);
}
