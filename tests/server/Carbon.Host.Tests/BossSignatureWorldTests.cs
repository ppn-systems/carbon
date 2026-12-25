// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The boss signature piece in the live world (prompt 127): once per kill, and listed in the codex.</summary>
public sealed class BossSignatureWorldTests
{
    private const ulong Conn = 83UL;
    private const string Boss = "gnoll_warchief";
    private const string Piece = "warchief_fang_talisman";

    private static readonly string s_configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;

    [Fact]
    public void Kill_UnderABloodMoon_DropsTheCertainPieceOnce()
    {
        GameEconomy economy = CertainPiece();
        CreatureContent creatures = TestCreatures.WithoutWanderers();
        AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
        {
            WorldKind = WorldKind.Overworld,
            WorldSeed = 1337UL,
            TileSize = 32f,
            Frequency = 0.0008f,
            TickRate = 30,
            ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
            CharacterStore = Substitute.For<ICharacterStore>(),
            OutboundSink = new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
            Economy = economy,
            Creatures = creatures,
            Entropy = TestGameplayEntropy.Create(88UL),
            Time = new ManualClock(),
        });
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        world.TryEnterWorld(Conn, new CharacterRecord(
            Guid.NewGuid(), Guid.NewGuid(), "Hunter", Power: 100UL, Look: default, PositionX: spawn.X, PositionY: spawn.Y,
            CurrentHealth: 100f, MaxHealth: 100f, SelectedHotbarSlot: 0,
            InventoryBlob: InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)),
            UpdatedAtUtc: ManualClock.DefaultStart, Flags: CharacterTraits.StarterLoadoutGranted)).Status.Should().Be(OpStatus.Ok);
        world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();

        // Night, then the event, so it is active and grants its bonus loot rolls.
        WorldEnvironmentState environment = (WorldEnvironmentState)typeof(AuthoritativeWorld)
            .GetField("_environment", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        environment.SetTimeOfDayHours(22f, world.CurrentTick, 30);
        environment.SetNightEventManual(NightEventKind.BloodMoon, world.CurrentTick, 30);
        world.GetEnvironmentSnapshot().NightEventPhase.Should().Be(NightEventPhase.Active);
        creatures.Spawning.BloodMoon.BonusLootRolls.Should().BePositive();

        ushort archetype = (ushort)Enumerable.Range(0, creatures.Catalog.Definitions.Length)
            .First(i => creatures.Catalog.Definitions[i].LootTableId == Boss);
        Vector2 at = world.Simulation.Entities.GetTransform(hero!.Entity).Position + new Vector2(24f, 0f);
        ScaledMonsterStats stats = new MonsterScaling(creatures.Spawning).Compute(0f, false, creatures.Catalog.GetDefinition(archetype));
        Entity boss = MonsterFactory.Spawn(
            world.Simulation, creatures.Catalog, archetype, at, in stats,
            creatures.Spawning.MonsterLayer, creatures.Spawning.TargetLayerMask, rankOverride: MonsterRank.Boss);
        world.StepFixedTick();

        for (int i = 0; i < 90 && world.Simulation.Entities.IsAlive(boss); i++)
        {
            ref Transform2D transform = ref world.Simulation.Entities.GetTransform(boss);
            transform = transform with { Position = at };
            world.Simulation.Entities.SetHealth(boss, new HealthComponent(0.5f, 100f));
            world.Simulation.Entities.SetHealth(hero.Entity, new HealthComponent(100f, 100f));
            _ = world.EnqueueAttackInput(Conn, 0UL, at, 0);
            world.StepFixedTick();
        }

        world.Simulation.Entities.IsAlive(boss).Should().BeFalse();
        uint piece = economy.ItemRules.ItemCatalog.ResolveId(Piece);
        world.GroundLootItemIds.Count(id => id == piece).Should().Be(1);
    }

    [Fact]
    public void CodexDrops_OfABoss_ListItsPiece()
    {
        GameEconomy economy = GameEconomy.LoadFromDirectory(s_configDir);
        MonsterCatalog monsters = TestCreatures.WithoutWanderers().Catalog;
        CodexCatalogMetadata metadata = new();

        metadata.Rebuild(monsters, economy);

        MonsterDefinition boss = monsters.Definitions.ToArray().First(m => m.LootTableId == Boss);
        metadata.GetPossibleDrops(boss.ArchetypeId).Should().Contain((ushort)economy.ItemRules.ItemCatalog.ResolveId(Piece));
    }

    private static GameEconomy CertainPiece()
    {
        static string Read(string file) => File.ReadAllText(Path.Combine(s_configDir, file));

        string shipped = Read("loot.json");
        string certain = shipped.Replace(
            $"\"item\": \"{Piece}\", \"chancePpm\": 20000", $"\"item\": \"{Piece}\", \"chancePpm\": 1000000", StringComparison.Ordinal);
        certain.Should().NotBe(shipped);
        return GameEconomy.Load(
            Read("items.json"), Read("recipes.json"), Read("economy.json"), Read("crafting_fees.json"), certain,
            Read("enhancement.json"), Read("repair.json"), treasureJson: Read("treasure.json"));
    }
}
