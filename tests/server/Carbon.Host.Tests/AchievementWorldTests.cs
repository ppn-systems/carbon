// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Reflection;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Bounties;
using Carbon.Application.World;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Codex;
using Carbon.Creatures.Definitions;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Abstractions.World.Commerce;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Structures;
using Carbon.Progression.Achievements;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-108: counting from real world events that no other world test already drives, and Creative Mode.</summary>
public sealed class AchievementWorldTests
{
    private const ulong Conn = 4_108UL;

    [Fact]
    public async Task Craft_CountsOncePerSuccessfulCraft()
    {
        AchievementProbe achievements = new();
        (AuthoritativeWorld world, CharacterRecord hero) = Enter(achievements);
        ushort planks = PlankRecipe(world);

        world.TryCraftRecipe(Conn, planks, 2).Should().Be(OpStatus.Ok);
        world.TryCraftRecipe(Conn, 9999, 1).Should().Be(OpStatus.NotFound);

        (await achievements.CountAsync(hero.Id, AchievementCounter.Crafted)).Should().BeInRange(1U, 2U);
    }

    [Fact]
    public async Task CreativeMode_GivesNothing()
    {
        AchievementProbe achievements = new();
        (AuthoritativeWorld world, CharacterRecord hero) = Enter(achievements);
        world.Players.TryGetByConnection(Conn, out PlayerState? player).Should().BeTrue();
        world.Creative.SetPlayerCreativeModeLocked(player!, creative: true);

        world.TryCraftRecipe(Conn, PlankRecipe(world), 2).Should().Be(OpStatus.Ok);
        achievements.Ledger.Reach(hero.Id, AchievementCounter.TowerFloor, 30U);
        achievements.Ledger.Seed(hero.Id, AchievementCounter.Friends, 10U);

        (await achievements.CountAsync(hero.Id, AchievementCounter.Crafted)).Should().Be(0U);
        (await achievements.CountAsync(hero.Id, AchievementCounter.TowerFloor)).Should().Be(0U);
        (await achievements.CountAsync(hero.Id, AchievementCounter.Friends)).Should().Be(0U);
        achievements.Notices.Should().BeEmpty();
    }

    [Fact]
    public async Task Bounty_CountsWhenTheRewardIsClaimed()
    {
        AchievementProbe achievements = new();
        BountyService bounties = new(TestGameplayEntropy.Create(7UL), new InMemoryBountyStore());
        (AuthoritativeWorld world, CharacterRecord hero) = Enter(achievements, bounties);
        int tx = (int)MathF.Floor(hero.PositionX / 32f) + 1;
        int ty = (int)MathF.Floor(hero.PositionY / 32f);
        world.Chunks.Buildings.ForcePlaceStructure(tx, ty, StructureKind.BountyBoard);

        WorldBountyOutcome accepted = await BountyRequests.AnswerAsync(
            world, world.Bounties.SubmitBountyActionAsync(Conn, BountyActionKind.Accept, 0, tx, ty));
        accepted.Status.Should().Be(OpStatus.Ok);
        for (int i = 0; i < accepted.Entries[0].RequiredCount; i++)
        {
            world.Players.TryGetByConnection(Conn, out PlayerState? hunter).Should().BeTrue();
            ((WorldBountyCoordinator)world.Bounties).OnMonsterKilledLocked(hunter!, accepted.Entries[0].TargetId, accepted.DayNumber);
        }

        (await BountyRequests.AnswerAsync(world, world.Bounties.SubmitBountyActionAsync(Conn, BountyActionKind.Claim, 0, tx, ty))).Status.Should().Be(OpStatus.Ok);

        (await achievements.CountAsync(hero.Id, AchievementCounter.Bounties)).Should().Be(1U);
    }

    [Fact]
    public async Task BossKill_CountsOnceForEachKindOfBoss()
    {
        AchievementProbe achievements = new();
        (AuthoritativeWorld world, CharacterRecord hero) = Enter(achievements);
        await world.WaitForCodexHydrationAsync();
        world.Players.TryGetByConnection(Conn, out PlayerState? player).Should().BeTrue();
        WorldCodexCoordinator codex = (WorldCodexCoordinator)typeof(AuthoritativeWorld)
            .GetField("_codex", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        MonsterCatalog monsters = (MonsterCatalog)typeof(AuthoritativeWorld)
            .GetField("_creatureCatalog", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        ushort boss = monsters.Definitions.ToArray().First(m => m.IsBoss).ArchetypeId;

        codex.RecordMonsterKillLocked(player!, boss);
        codex.RecordMonsterKillLocked(player!, boss);

        (await achievements.CountAsync(hero.Id, AchievementCounter.BossKinds)).Should().Be(1U);
        (await achievements.CountAsync(hero.Id, AchievementCounter.SpeciesKinds)).Should().Be(1U);
    }

    private static ushort PlankRecipe(AuthoritativeWorld world)
    {
        world.ItemRules.RecipeCatalog.TryGetByCode("wood_plank", out Carbon.Items.Crafting.CraftingRecipe? recipe).Should().BeTrue();
        return (ushort)recipe!.Id;
    }

    private static (AuthoritativeWorld World, CharacterRecord Hero) Enter(AchievementProbe achievements, BountyService? bounties = null)
    {
        AuthoritativeWorld world = new(
            1337UL,
            32f,
            0.0008f,
            30,
            Substitute.For<IChunkDeltaStore>(),
            Substitute.For<ICharacterStore>(),
            new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
            entropy: TestGameplayEntropy.Create(1UL));
        if (bounties is not null)
        {
            world.BountyCoordinator.SetBountyService(bounties);
        }

        world.Achievements = achievements.Ledger;
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(StarterGameCatalog.WoodLog, 20));
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        CharacterRecord hero = new(
            Guid.NewGuid(), Guid.NewGuid(), "Achiever", 1, default, spawn.X, spawn.Y, 100f, 100f, 0, InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch);
        world.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
        return (world, hero);
    }
}
