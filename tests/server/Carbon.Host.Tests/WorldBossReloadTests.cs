// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;
using Carbon.Creatures.Components;
using Carbon.Economy.WorldBoss;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary><c>world_boss.json</c> reloaded under a turn (ADR-102): the announced boss and a waiting claim keep their monster.</summary>
public sealed class WorldBossReloadTests
{
    private const string Shorter = "shorter";
    private const string Turned = "turned";
    private const string Gone = "gone";

    [Theory]
    [InlineData(Shorter)]
    [InlineData(Turned)]
    [InlineData(Gone)]
    public void Reload_AfterTheAnnouncement_TheAnnouncedMonsterRisesEndsOnceAndPaysEachOnce(string change)
    {
        WorldBossFixture f = new(secret: SecretThatPicksTheLastSpecies(), players: 2, tune: SpeciesPartsAlways);
        WorldBossSpecies announced = f.Economy.WorldBoss!.Settings.Species[^1];
        f.At(-600);
        f.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.Announced);

        f.Reload(j => Change(j, change, announced.Monster));
        f.At(0);
        f.Protect();

        f.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.Active);
        ushort index = f.World.Simulation.Entities.GetComponent<MonsterComponent>(f.World.WorldBoss.WorldBossEntity).MonsterIndex;
        WorldProbe.Creatures(f.World).GetDefinition(index).Id.Should().Be(announced.Monster);

        f.World.LandBlowOnWorldBoss(2UL, f.BossMaxHealth * 0.2f);
        f.Step(1);
        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth);
        f.Step(5 * WorldBossFixture.TickRate);

        f.Notices.Received(1).Notify(1UL, SystemNoticeKind.WorldBossDefeated, Arg.Is<string[]>(a => a[0] == announced.Monster));
        ShouldBePaidOnce(f, 1UL, announced, change);
        ShouldBePaidOnce(f, 2UL, announced, change);
    }

    [Theory]
    [InlineData(Shorter)]
    [InlineData(Turned)]
    [InlineData(Gone)]
    public void Reload_WhileAClaimWaits_ItIsPaidForItsMonster(string change)
    {
        WorldBossFixture f = new(secret: SecretThatPicksTheLastSpecies(), players: 2, tune: SpeciesPartsAlways);
        WorldBossSpecies announced = f.Economy.WorldBoss!.Settings.Species[^1];
        f.Raise();
        f.World.LandBlowOnWorldBoss(2UL, f.BossMaxHealth * 0.2f);
        f.Step(1);
        f.World.LeaveWorld(2UL).Should().BeTrue();
        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth);
        f.Step();

        f.Reload(j => Change(j, change, announced.Monster));
        f.Enter(2UL);
        f.Step(5 * WorldBossFixture.TickRate);

        ShouldBePaidOnce(f, 2UL, announced, change);
    }

    // With both chances certain, a share holds one of each part of its species, or neither when the species left the list.
    private static void ShouldBePaidOnce(WorldBossFixture f, ulong connection, WorldBossSpecies species, string change)
    {
        int expected = change == Gone ? 0 : 1;
        (int Material, int Signature, long Gold) paid = Share(f, connection, species);
        paid.Material.Should().Be(expected);
        paid.Signature.Should().Be(expected);
        if (change == Gone)
        {
            paid.Gold.Should().BePositive("the rest of the reward is paid");
        }

        f.Step(5 * WorldBossFixture.TickRate);
        Share(f, connection, species).Should().Be(paid);
    }

    private static (int Material, int Signature, long Gold) Share(WorldBossFixture f, ulong connection, WorldBossSpecies species)
    {
        InventoryContainer bag = f.Player(connection).Inventory;
        return (
            bag.CountItem(f.Economy.ItemRules.ItemCatalog.ResolveId(species.Material)),
            bag.CountItem(f.Economy.ItemRules.ItemCatalog.ResolveId(species.Signature)),
            f.Player(connection).Wallet.Gold);
    }

    private static void SpeciesPartsAlways(JsonObject boss)
    {
        boss["bossMaterialChance"] = 1f;
        boss["signatureChance"] = 1f;
    }

    private static void Change(JsonObject boss, string change, string announced)
    {
        SpeciesPartsAlways(boss);
        List<JsonNode> species = [.. boss["species"]!.AsArray().Select(n => n!.DeepClone())];
        switch (change)
        {
            case Shorter:
                species.RemoveAt(0);
                break;
            case Turned:
                species.Reverse();
                break;
            default:
                _ = species.RemoveAll(n => (string)n["monster"]! == announced);
                break;
        }

        boss["species"] = new JsonArray([.. species]);
    }

    private static ulong SecretThatPicksTheLastSpecies()
    {
        int count = new WorldBossFixture().Economy.WorldBoss!.Settings.Species.Count;
        ulong secret = 1UL;
        while (WorldBossRules.PickSpecies(TestGameplayEntropy.Create(secret).WorldBossKey, 1000L, count) != count - 1)
        {
            secret++;
        }

        return secret;
    }
}
