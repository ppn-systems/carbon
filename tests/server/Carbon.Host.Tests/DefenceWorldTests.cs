// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Abstractions.Persistence;
using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Defence;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Application.World.Defence;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Containers;
using Carbon.Items.Catalog;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Structures;
using Carbon.Simulation.ECS;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using static Carbon.Host.Tests.DefenceWorldFixture;
using Carbon.Progression.Achievements;

namespace Carbon.Host.Tests;

/// <summary>Base defence through the authoritative world (ADR-096).</summary>
public sealed class DefenceWorldTests
{
    [Fact]
    public async Task ADefender_IsNotFreeForAGuildWar()
    {
        using DefenceWorldFixture f = await DefenceWorldFixture.CreateAsync().ConfigureAwait(true);
        await f.EnterWithPostAsync().ConfigureAwait(true);
        f.World.IsFreeForWar(DefenceWorldFixture.Conn).Should().BeTrue("no battle runs yet");

        f.Blow();

        f.World.Defence.Battles.Should().ContainSingle();
        f.World.IsFreeForWar(DefenceWorldFixture.Conn).Should().BeFalse("they are holding their base");
    }

    [Fact]
    public async Task Horn_WhileTheServerCloses_StartsNothingAndStaysInTheBag()
    {
        using DefenceWorldFixture f = await DefenceWorldFixture.CreateAsync().ConfigureAwait(true);
        await f.EnterWithPostAsync().ConfigureAwait(true);
        f.World.Doors.IsClosed = true;

        f.Blow();

        f.World.Defence.Battles.Should().BeEmpty();
        f.Count(f.Horn).Should().Be(3);
    }

    [Fact]
    public async Task Horn_BesideTheOwnPost_StartsWaveOneAtTheHighestDefenderLevel()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(true);
        Guid friend = await f.EnterAsync(962UL, power: 5_000UL).ConfigureAwait(true);
        f.World.LoadBuildPermissions([(StructureOwners.OwnerIdOf(owner), StructureOwners.OwnerIdOf(friend))]);

        f.Blow();

        DefenceBattle battle = f.Battle;
        battle.Monsters.Should().HaveCount(6);
        battle.Level.Should().Be(f.World.Progression.StagePower.GetEquivalentStage(5_000UL)).And.BeGreaterThan(f.World.Progression.StagePower.GetEquivalentStage(100UL));
        Vector2 post = new((f.Post.X + 0.5f) * TileSize, (f.Post.Y + 0.5f) * TileSize);
        foreach (Vector2 spawned in f.MonsterPositions())
        {
            (Vector2.Distance(spawned, post) / TileSize).Should().BeInRange(19f, 31.5f);
        }

        f.Count(f.Horn).Should().Be(2, "a started battle spends one horn");
        f.Statuses(DefencePhase.Active).Should().NotBeEmpty();
        f.Statuses(DefencePhase.Active, 962UL).Should().NotBeEmpty("a defender sees the battle too");
    }

    [Fact]
    public async Task Waves_FollowAtOnceWhenSlainAndAfterNinetySecondsOtherwise_AndTheLastHasOneElite()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(true);
        await f.EnterDistantGuardAsync(owner).ConfigureAwait(true);
        f.Blow();

        f.StepKeepingThePost(88);
        f.World.Defence.Battles.Should().ContainSingle(string.Join(", ", f.Sink.DefenceStatuses.Select(s => $"{s.Status.Phase}/{s.Status.Seconds}").TakeLast(5)));
        f.Battle.Clock.Wave.Should().Be(0, "the first wave lives for up to 90 s");
        f.StepKeepingThePost(4);
        f.Battle.Clock.Wave.Should().Be(1);

        int[] sizes = [6, 8, 10, 12, 14];
        for (int wave = 2; wave < sizes.Length; wave++)
        {
            f.World.SlayBattleMonsters(Conn);
            f.Step(TickRate);
            f.Battle.Clock.Wave.Should().Be(wave);
            f.Battle.Monsters.Should().HaveCount(sizes[wave]);
        }

        f.MonsterRanks().Count(rank => rank >= MonsterRank.Elite).Should().Be(1);
    }

    [Fact]
    public async Task Victory_EndsOnceAndPaysOnce()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        AchievementProbe achievements = new();
        f.World.Shared.Achievements.Set(achievements.Ledger);
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(true);
        f.Blow();
        int dropsBefore = f.Drops();

        f.Win();
        int paid = f.Drops() - dropsBefore;
        f.Step(20 * TickRate);

        paid.Should().BeGreaterThan(1, "the post bursts materials and gold");
        (f.Drops() - dropsBefore).Should().Be(paid, "a won battle pays once");
        f.Statuses(DefencePhase.Won).Should().ContainSingle();
        (await achievements.CountAsync(owner, AchievementCounter.DefencesWon).ConfigureAwait(true)).Should().Be(1U);
    }

    [Fact]
    public async Task FallenPost_EndsOnceAsALossAndPaysNothing()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        _ = await f.EnterWithPostAsync().ConfigureAwait(true);
        f.Blow();
        int dropsBefore = f.Drops();

        f.Break(f.Post.X, f.Post.Y);
        f.Step(5 * TickRate);

        f.World.Defence.Battles.Should().BeEmpty();
        f.Statuses(DefencePhase.PostFallen).Should().ContainSingle();
        f.Drops().Should().Be(dropsBefore);
    }

    [Fact]
    public async Task NoDefenderForThirtySeconds_EndsTheBattleWithoutAReward()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        _ = await f.EnterWithPostAsync().ConfigureAwait(true);
        _ = await f.EnterAsync(962UL, f.World.DefaultSpawnWorldPosition + new Vector2(200f * TileSize, 0f)).ConfigureAwait(true);
        f.Blow();
        int dropsBefore = f.Drops();
        f.World.LeaveWorld(Conn).Should().BeTrue("the only entitled player leaves");

        f.Step(28 * TickRate);
        f.World.Defence.Battles.Should().ContainSingle();
        f.Step(4 * TickRate);

        f.World.Defence.Battles.Should().BeEmpty();
        f.Drops().Should().Be(dropsBefore);
    }

    [Fact]
    public async Task BrokenStructures_ComeBackOnceAtHalfDurabilityAsTheyWere()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(true);
        (int x, int y) = (f.Post.X, f.Post.Y + 3);
        f.Place(owner, x, y, StructureKind.WoodFloor);
        f.Place(owner, x, y, StructureKind.WoodWall);
        f.Place(owner, x + 2, y, StructureKind.Furnace);
        f.Place(owner, x + 3, y - 1, StructureKind.WoodWall);
        f.Place(owner, x + 3, y + 1, StructureKind.WoodWall);
        f.Place(owner, x + 3, y, StructureKind.WoodDoor, StructureRotation.East);
        f.Place(owner, x + 4, y, StructureKind.SpikeTrap);
        f.Place(owner, x + 6, y, StructureKind.WoodChest);
        FurnaceState loaded = new() { InputItemId = (ushort)f.Economy.Items.ResolveId("copper_ore"), InputCount = 7 };
        f.SetFurnace(x + 2, y, in loaded);
        float wall = f.Structure(x, y).MaxDurability;
        int logs = f.Count(f.Economy.Items.ResolveId("wood_log"));
        f.Blow();
        int dropsBefore = f.Drops();

        f.Break(x, y);
        f.Break(x + 2, y);
        f.Break(x + 3, y);
        f.Break(x + 4, y);
        f.Break(x + 6, y);
        f.Step(2);

        f.World.Chunks.Buildings.TryGetStructure(x + 6, y, out _).Should().BeTrue("monsters never break a chest");
        f.Drops().Should().Be(dropsBefore, "losing a structure or a trap drops nothing");
        f.World.PlaceOwnedStructure(owner, x, y, StructureKind.StoneWall, StructureRotation.North)
            .Should().NotBe(Carbon.Maps.Building.Placement.BuildOutcomeCode.Ok, "the tile of a broken structure is locked");
        _ = f.World.TryDemolishStructure(Conn, x, y);

        f.Win();

        StructureTile restored = f.Structure(x, y);
        restored.Type.Should().Be(StructureKind.WoodWall);
        restored.CurrentDurability.Should().BeApproximately(wall * 0.5f, 0.01f);
        f.Record(x, y).OwnerId.Should().Be(StructureOwners.OwnerIdOf(owner));
        f.Record(x, y).FloorBeneath.Should().Be(StructureKind.WoodFloor);
        f.Record(x + 3, y).Rotation.Should().Be(StructureRotation.East);
        f.Furnace(x + 2, y).InputCount.Should().Be(7, "the content comes back once, not twice and not empty");
        f.World.Chunks.Buildings.TryGetStructure(x + 4, y, out StructureTile trap).Should().Be(false, $"a spent trap stays gone ({trap.Type})");
        f.Count(f.Economy.Items.ResolveId("wood_log")).Should().Be(logs);
    }

    [Theory]
    [OnEachProvider]
    public async Task Restart_InTheMiddleOfABattle_RestoresTheBaseAndReturnsTheHorn(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using DefenceWorldFixture f = await CreateAsync(database: database).ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync(horns: 1).ConfigureAwait(true);
        (int x, int y) = (f.Post.X, f.Post.Y + 3);
        f.Place(owner, x, y, StructureKind.WoodWall);
        float wall = f.Structure(x, y).MaxDurability;
        f.Blow();
        f.Count(f.Horn).Should().Be(0);
        f.Break(x, y);
        f.Step(2);

        await f.RestartAsync().ConfigureAwait(true);

        f.World.Defence.Battles.Should().BeEmpty("a restart cancels the battle");
        f.Structure(x, y).CurrentDurability.Should().BeApproximately(wall * 0.5f, 0.01f);
        f.Record(x, y).OwnerId.Should().Be(StructureOwners.OwnerIdOf(owner));
        f.Reenter(Conn, new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
        f.Step(2 * TickRate);
        f.Count(f.Horn).Should().Be(1, "the cancelled battle gives the horn back");
        f.Statuses(DefencePhase.Cancelled).Should().ContainSingle();

        await f.RestartAsync().ConfigureAwait(true);
        f.Reenter(Conn, new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
        f.Step(2 * TickRate);
        f.Count(f.Horn).Should().Be(0, "the horn is returned only once");
    }

    [Theory]
    [InlineData(1, "slots[35:405x1] gold 0 diamonds 0 wallet 1 bag marked")]
    [InlineData(0, "slots[] gold 0 diamonds 0 wallet 1 bag unmarked")]
    [InlineData(-1, "slots[] gold 0 diamonds 0 wallet 1 bag unmarked")]
    public async Task OwedHorn_Table(int free, string expected)
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using DefenceWorldFixture f = await CreateAsync(database: database).ConfigureAwait(true);
        _ = await f.EnterWithPostAsync(horns: 1).ConfigureAwait(true);
        f.Blow();
        f.Step(2);
        await f.RestartAsync().ConfigureAwait(true);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit - Math.Max(0, free); i++)
        {
            bag.SetSlot(i, new ItemSlot(StarterGameCatalog.WoodAxe, 1));
        }

        f.Reenter(Conn, bag);
        f.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
        if (free < 0)
        {
            PaymentPicture.Lock(f.World, state!);
        }

        PaymentPicture picture = PaymentPicture.Take(state!, f.Sink);

        f.Step(2 * TickRate);

        picture.Read().Should().Be(expected);
    }

    [Fact]
    public async Task Horn_IsKeptByEveryRefusal()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        _ = await f.EnterAsync(Conn).ConfigureAwait(true);
        f.Blow();
        f.Statuses(DefencePhase.NoPost).Should().ContainSingle();

        Guid stranger = await f.EnterAsync(962UL).ConfigureAwait(true);
        f.Place(stranger, f.Post.X, f.Post.Y, StructureKind.GuardPost);
        f.Step(TickRate); // the wait of the refused horn
        f.Blow();
        f.Statuses(DefencePhase.NoRights).Should().ContainSingle();

        f.World.Defence.Battles.Should().BeEmpty();
        f.Count(f.Horn).Should().Be(3);
    }

    [Fact]
    public async Task Horn_NearAVillage_IsRefused()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        Vector2 village = f.FindSpotNearVillage();
        _ = await f.EnterAsync(Conn, village).ConfigureAwait(true);

        f.Blow();

        f.Statuses(DefencePhase.Forbidden).Should().ContainSingle();
        f.World.Defence.Battles.Should().BeEmpty();
        f.Count(f.Horn).Should().Be(3);
    }

    [Theory]
    [InlineData(WorldKind.TownHub)]
    [InlineData(WorldKind.Dungeon)]
    public async Task Horn_OutsideTheOverworld_StartsNothing(WorldKind kind)
    {
        using DefenceWorldFixture f = await CreateAsync(kind).ConfigureAwait(true);
        _ = await f.EnterAsync(Conn).ConfigureAwait(true);

        f.Blow();

        f.World.Defence.Battles.Should().BeEmpty();
        f.Count(f.Horn).Should().Be(3);
        // Skyhaven is a safe zone and takes no attack input at all; a cavern says why.
        f.Statuses(DefencePhase.Forbidden).Should().HaveCount(kind == WorldKind.Dungeon ? 1 : 0);
    }

    [Theory]
    [OnEachProvider]
    public async Task Horn_WithinTwoHoursOfABattle_IsRefused_AlsoAtASecondPostAndAfterARestart(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using DefenceWorldFixture f = await CreateAsync(database: database).ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(true);
        f.Blow();
        f.Win();

        f.Blow();
        f.Statuses(DefencePhase.Cooldown).Should().ContainSingle().Which.Seconds.Should().BeInRange(7190, 7200);
        f.Place(owner, f.Post.X - 4, f.Post.Y, StructureKind.GuardPost);
        f.Blow();

        f.World.Defence.Battles.Should().BeEmpty("a second post of the same owner shares the cooldown");
        f.Count(f.Horn).Should().Be(2);

        await f.RestartAsync().ConfigureAwait(true);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(f.Horn, 1));
        f.Reenter(Conn, bag);
        f.Blow();
        f.World.Defence.Battles.Should().BeEmpty("the cooldown is saved with the world");
        f.Count(f.Horn).Should().Be(1);
    }

    [Fact]
    public async Task Horn_ForANinthBattle_IsRefused()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        for (ulong i = 0; i < 9; i++)
        {
            (int x, int y) = f.FindOpenSpot((int)i);
            Vector2 at = new((x + 0.5f) * TileSize, (y + 0.5f) * TileSize);
            Guid owner = await f.EnterAsync(Conn + i, at).ConfigureAwait(true);
            f.Grant(Guid.Empty, owner); // The floor the probe left there is not the owner's otherwise (ADR-136 D4).
            f.Place(owner, x + 2, y, StructureKind.GuardPost);
        }

        f.Step(TickRate);
        for (ulong i = 0; i < 9; i++)
        {
            // All on one tick, before the first waves can reach anyone.
            f.World.EnqueueAttackInput(Conn + i, 0UL, f.World.DefaultSpawnWorldPosition, 0);
        }

        f.Step(1);

        f.World.Defence.Battles.Should().HaveCount(8, string.Join(", ", f.Sink.DefenceStatuses.Select(s => $"{s.ConnectionId}:{s.Status.Phase}").Distinct()));
        f.Statuses(DefencePhase.WorldFull, Conn + 8).Should().ContainSingle();
        f.Count(f.Horn, Conn + 8).Should().Be(3);
    }

    [Fact]
    public async Task BattleMonsters_PayNothingAndLeaveWhenItEnds()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        _ = await f.EnterWithPostAsync().ConfigureAwait(true);
        f.Blow();
        f.World.TryGetPurse(Conn, out long goldBefore, out _).Should().BeTrue();
        ulong power = PowerOf(f.World, Conn);
        f.Step(8 * TickRate); // The wave reaches the base, so a drop would be in sight.
        int drops = f.Drops();

        f.World.SlayBattleMonsters(Conn);
        f.Step(TickRate);

        f.Drops().Should().Be(drops, "a battle monster drops nothing");
        PowerOf(f.World, Conn).Should().Be(power);
        f.World.TryGetPurse(Conn, out long gold, out _).Should().BeTrue();
        gold.Should().Be(goldBefore);

        Entity[] alive = [.. f.Battle.Monsters];
        alive.Should().NotBeEmpty();
        f.Break(f.Post.X, f.Post.Y);
        f.Step(2);
        alive.Should().OnlyContain(monster => !f.World.Simulation.Entities.IsAlive(monster));
    }

    [Fact]
    public async Task Neighbour_WhoNeverGrantedTheOwner_KeepsWallAndTrap()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(true);
        Vector2 far = f.World.DefaultSpawnWorldPosition - new Vector2(36f * TileSize, 0f);
        Guid neighbour = await f.EnterAsync(962UL, far, horns: 0).ConfigureAwait(true);
        f.Grant(owner, neighbour); // One way only: the neighbour never granted the owner.
        (int wallX, int wallY) = (f.Post.X, f.Post.Y + 6);
        (int trapX, int trapY) = (f.Post.X, f.Post.Y - 6);
        (int ownX, int ownY) = (f.Post.X - 6, f.Post.Y);
        f.Place(neighbour, wallX, wallY, StructureKind.WoodWall);
        f.Place(neighbour, trapX, trapY, StructureKind.SpikeTrap);
        f.Place(owner, ownX, ownY, StructureKind.WoodWall);
        float wallBefore = f.Structure(wallX, wallY).CurrentDurability;
        float trapBefore = f.Structure(trapX, trapY).CurrentDurability;
        float ownBefore = f.Structure(ownX, ownY).CurrentDurability;
        f.Blow();

        f.HoldMonstersAt(wallX, wallY + 1, 3);
        f.HoldMonstersAt(trapX, trapY, 3);
        f.HoldMonstersAt(ownX - 1, ownY, 3);

        (!f.World.Chunks.Buildings.TryGetStructure(ownX, ownY, out StructureTile struck) || struck.CurrentDurability < ownBefore)
            .Should().BeTrue("the monsters do strike the plot");
        f.Structure(wallX, wallY).CurrentDurability.Should().Be(wallBefore);
        f.Structure(trapX, trapY).CurrentDurability.Should().Be(trapBefore);
        f.Break(wallX, wallY);
        f.World.PlaceOwnedStructure(neighbour, wallX, wallY, StructureKind.WoodWall, StructureRotation.North)
            .Should().Be(Carbon.Maps.Building.Placement.BuildOutcomeCode.Ok, "the neighbour's tile is not locked");
    }

    [Fact]
    public async Task Horn_ByAGuest_IsRefused()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(true);
        Guid guest = await f.EnterAsync(962UL).ConfigureAwait(true);
        f.Grant(owner, guest);
        f.Grant(guest, owner);

        f.Blow(962UL);

        f.Statuses(DefencePhase.NoRights, 962UL).Should().ContainSingle();
        f.World.Defence.Battles.Should().BeEmpty();
        f.Count(f.Horn, 962UL).Should().Be(3);
    }

    [Theory]
    [OnEachProvider]
    public async Task Horn_OnAPostThatStillOwesAHorn_IsRefused_AndTheHornComesBackOnce(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using DefenceWorldFixture f = await CreateAsync(database: database).ConfigureAwait(true);
        _ = await f.EnterWithPostAsync(horns: 1).ConfigureAwait(true);
        f.Blow();
        await f.RestartAsync().ConfigureAwait(true);

        // The blower is offline and another player's post now stands on the tile.
        f.Break(f.Post.X, f.Post.Y);
        Guid stranger = await f.EnterAsync(962UL).ConfigureAwait(true);
        f.Place(stranger, f.Post.X, f.Post.Y, StructureKind.GuardPost);
        f.Blow(962UL);
        f.Step(2 * TickRate);

        f.Statuses(DefencePhase.HornOwed, 962UL).Should().ContainSingle();
        f.World.Defence.Battles.Should().BeEmpty();
        f.Count(f.Horn, 962UL).Should().Be(3);

        f.Reenter(Conn, new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
        f.Step(3 * TickRate);
        f.Count(f.Horn).Should().Be(1);
        f.Count(f.Horn, 962UL).Should().Be(3);
    }

    [Fact]
    public async Task OwedHorn_WithAFullBag_StaysOwed_AndNeverFillsTheWornSlots()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        _ = await f.EnterWithPostAsync(horns: 1).ConfigureAwait(true);
        f.Blow();
        await f.RestartAsync().ConfigureAwait(true);
        InventoryContainer full = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            full.SetSlot(i, new ItemSlot(f.Economy.Items.ResolveId("wood_sword"), 1));
        }

        f.Reenter(Conn, full);
        f.Step(2 * TickRate);
        f.Count(f.Horn).Should().Be(0);

        _ = f.World.LeaveWorld(Conn);
        f.Reenter(Conn, new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
        f.Step(2 * TickRate);
        f.Count(f.Horn).Should().Be(1, "it stayed owed");
    }

    [Fact]
    public async Task LinkedOwners_ShareOnePlot_AndAStrangerNeverBlocks()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(true);
        Guid friend = await f.EnterAsync(962UL, f.At(f.Post.X, f.Post.Y + 2)).ConfigureAwait(true);
        Guid stranger = await f.EnterAsync(963UL, f.At(f.Post.X, f.Post.Y - 2)).ConfigureAwait(true);
        f.Grant(owner, friend);
        f.Grant(friend, owner);
        f.Place(friend, f.Post.X, f.Post.Y + 3, StructureKind.GuardPost);
        f.Place(stranger, f.Post.X, f.Post.Y - 3, StructureKind.GuardPost);
        f.Blow();

        f.Blow(962UL);
        f.Statuses(DefencePhase.Busy, 962UL).Should().ContainSingle("a linked owner's plot is the same plot");
        f.Blow(963UL);
        f.World.Defence.Battles.Should().HaveCount(2, "a stranger's overlapping plot never blocks");

        f.Win();
        f.Blow(962UL);
        f.Statuses(DefencePhase.Cooldown, 962UL).Should().ContainSingle();
    }

    [Fact]
    public async Task AnotherOwnersBattleOnTheSameTile_KeepsTheEarlierCooldown()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(true);
        f.Blow();
        f.Win();
        f.Break(f.Post.X, f.Post.Y);
        Guid stranger = await f.EnterAsync(962UL).ConfigureAwait(true);
        f.Place(stranger, f.Post.X, f.Post.Y, StructureKind.GuardPost);
        f.Blow(962UL);
        f.World.Defence.Battles.Should().ContainSingle();
        f.Win(962UL);
        f.Break(f.Post.X, f.Post.Y);
        f.Place(owner, f.Post.X, f.Post.Y, StructureKind.GuardPost);

        f.Blow();

        f.World.Defence.Battles.Should().BeEmpty();
        f.Statuses(DefencePhase.Cooldown).Should().ContainSingle();
    }

    [Theory]
    [OnEachProvider]
    public async Task HeldBag_NeitherSpendsNorReceivesAHorn(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using DefenceWorldFixture f = await CreateAsync(database: database).ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync(horns: 1).ConfigureAwait(true);
        f.World.HoldSaves(owner, hold: true);
        f.Blow();

        f.Statuses(DefencePhase.BagLocked).Should().ContainSingle();
        f.World.Defence.Battles.Should().BeEmpty();
        f.Count(f.Horn).Should().Be(1);

        f.World.HoldSaves(owner, hold: false);
        f.Step(TickRate); // the wait of the refused horn
        f.Blow();
        await f.RestartAsync().ConfigureAwait(true);
        f.Reenter(Conn, new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
        f.World.HoldSaves(owner, hold: true);
        f.Step(2 * TickRate);
        f.Count(f.Horn).Should().Be(0, "nothing moves into a held bag");

        f.World.HoldSaves(owner, hold: false);
        f.Step(2 * TickRate);
        f.Count(f.Horn).Should().Be(1);
    }

    [Fact]
    public async Task RunningBattle_TicksWithoutAllocatingInSteadyState()
    {
        using DefenceWorldFixture f = await CreateAsync(sink: new TestSinks()).ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(true);
        await f.EnterDistantGuardAsync(owner).ConfigureAwait(true);
        f.Blow();

        // Warm-up covers chunk streaming and the siege reaching the base; the window stays inside the first wave.
        f.StepKeepingThePost(30);
        AllocationResult window = AllocationProbe.Measure(450, warmupIterations: 90, _ => f.World.StepFixedTick());

        f.World.Defence.Battles.Should().ContainSingle();
        window.BytesPerIteration.Should().BeLessThanOrEqualTo(ServerTickAllocationTests.MaxBytesPerTick, $"the battle runs on the world tick ({window})");
    }

    private static ulong PowerOf(AuthoritativeWorld world, ulong connectionId) =>
        world.Players.TryGetByConnection(connectionId, out PlayerState? player) ? player.Power : 0UL;
}
