// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Duels;
using Carbon.Economy.Vault;
using Carbon.Abstractions.World;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Economy.Currency;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Application.World.Players;
using Carbon.Economy.Tower;
using Carbon.Items.Tower;
using Carbon.Maps.Tower;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Progression.Achievements;

namespace Carbon.Host.Tests;

/// <summary>The challenge tower end to end (ADR-095).</summary>
public sealed class TowerWorldTests
{
    [Fact]
    public async Task Enter_SpawnsTheFirstWaveAtTheFloorLevel_AndAClearedFloorLeadsToTheNextAfterARest()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        f.KeeperNetworkId.Should().NotBe(0UL, "Skyhaven has a Tower Keeper");

        await f.EnterAsync(hero);

        f.WorldOf(hero).Should().BeSameAs(f.Tower);
        TowerBand band = TowerWorldFixture.Economy.Tower!.GetBand(1);
        f.Monsters().Should().HaveCount(band.Count);
        f.Monsters().Should().OnlyContain(m => m.Profile.Level == 5);
        f.LastStatus(hero).Floor.Should().Be(1);
        f.LastStatus(hero).MonstersLeft.Should().Be((byte)band.Count);
        f.LastStatus(hero).SecondsLeft.Should().Be(TowerWorldFixture.FloorSeconds);

        f.ClearWave();
        f.LastStatus(hero).Phase.Should().Be(TowerPhase.Break);
        f.Monsters().Should().BeEmpty("the next wave waits for the rest to end");

        f.Step((TowerWorldFixture.BreakSeconds * TowerWorldFixture.TickRate) + 1);
        f.LastStatus(hero).Phase.Should().Be(TowerPhase.Fighting);
        f.LastStatus(hero).Floor.Should().Be(2);
        f.Monsters().Should().NotBeEmpty();
    }

    [Fact]
    public async Task EveryFifthFloor_HasABoss_AndThirtiethFloorIsLevelOneHundredAndCompletesTheTower()
    {
        using TowerWorldFixture f = new();
        AchievementProbe achievements = new();
        f.Tower.Shared.Achievements.Set(achievements.Ledger);
        TowerWorldFixture.Climber hero = f.Join();
        await f.Store.SaveHighestFloorAsync(hero.Record.Id, 25);
        await f.EnterAsync(hero, 21);
        for (int floor = 22; floor <= 25; floor++)
        {
            f.Monsters().Should().NotContain(m => m.Profile.Rank == MonsterRank.Boss);
            f.ClimbOneFloor();
        }

        f.Monsters().Should().ContainSingle(m => m.Profile.Rank == MonsterRank.Boss);

        f.ClimbOneFloor();
        f.Monsters().Should().NotContain(m => m.Profile.Rank == MonsterRank.Boss);
        for (int floor = 27; floor <= TowerRules.FloorCount; floor++)
        {
            f.ClimbOneFloor();
        }

        f.LastStatus(hero).Floor.Should().Be(30);
        f.Monsters().Should().ContainSingle(m => m.Profile.Rank == MonsterRank.Boss);
        f.Monsters().Should().OnlyContain(m => m.Profile.Level == 100);

        f.ClimbOneFloor();

        f.Sink.TowerStatuses.Should().Contain(s => s.Status.EndReason == TowerEndReason.Completed);
        f.WorldOf(hero).Should().BeSameAs(f.Town);
        (await f.Store.LoadAsync(hero.Record.Id)).HighestFloor.Should().BeGreaterThanOrEqualTo(25);
        (await achievements.CountAsync(hero.Record.Id, AchievementCounter.TowerFloor).ConfigureAwait(true)).Should().Be(30U);
    }

    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(6, 4, false)]
    [InlineData(6, 5, true)]
    [InlineData(26, 30, true)]
    [InlineData(2, 30, false)]
    public async Task Checkpoints_AllowStartingOnlyAfterAMilestoneThatWasPassed(int floor, int highest, bool allowed)
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.Store.SaveHighestFloorAsync(hero.Record.Id, highest);

        TowerStatusSnapshot reply = await f.SendAsync(hero, WorldAsks.Tower.Enter, floor);

        reply.Error.Should().Be(allowed ? TowerError.None : TowerError.FloorLocked);
        f.WorldOf(hero).Should().BeSameAs(allowed ? f.Tower : f.Town);
    }

    [Fact]
    public async Task Death_EndsTheRunAndReturnsThePlayerAliveWithNothingLost()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.EnterAsync(hero);
        long gold = f.State(hero).Wallet.Gold;
        int items = f.State(hero).Inventory.Slots.ToArray().Sum(s => s.Quantity);
        f.SetHealth(hero, 0.5f, f.Health(hero).Max);

        for (int tick = 0; tick < TowerWorldFixture.FloorSeconds * TowerWorldFixture.TickRate && f.WorldOf(hero) == f.Tower; tick++)
        {
            f.Step(1);
        }

        AssertReturnedAlive(f, hero, TowerEndReason.Died);
        f.State(hero).Wallet.Gold.Should().Be(gold);
        f.State(hero).Inventory.Slots.ToArray().Sum(s => s.Quantity).Should().Be(items);
        f.Monsters().Should().BeEmpty();
    }

    [Fact]
    public async Task TimeOut_EndsTheRun()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.EnterAsync(hero);

        for (int tick = 0; tick < (TowerWorldFixture.FloorSeconds * TowerWorldFixture.TickRate) + 2 && f.WorldOf(hero) == f.Tower; tick++)
        {
            f.SetHealth(hero, 1_000_000f, 1_000_000f);
            f.Step(1);
        }

        AssertReturnedAlive(f, hero, TowerEndReason.TimedOut);
    }

    [Fact]
    public async Task Leave_EndsTheRun_AndASecondRunStartsFromACleanArena()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.EnterAsync(hero);
        List<ulong> first = f.Monsters().ConvertAll(m => m.NetworkId);

        (await f.SendAsync(hero, WorldAsks.Tower.Leave)).Error.Should().Be(TowerError.None);
        f.Step(1);

        AssertReturnedAlive(f, hero, TowerEndReason.Left);
        f.Monsters().Should().BeEmpty();

        TowerWorldFixture.Climber next = f.Join("Next");
        await f.EnterAsync(next);
        f.Monsters().Should().HaveCount(TowerWorldFixture.Economy.Tower!.GetBand(1).Count);
        f.Monsters().ConvertAll(m => m.NetworkId).Should().NotIntersectWith(first);
    }

    [Fact]
    public async Task Disconnect_WithinTheGrace_ResumesTheRun()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.EnterAsync(hero);
        Vector2 at = f.Position(hero);
        f.Directory.LeaveWorld(hero.Connection).Should().BeTrue();
        f.Step((TowerWorldFixture.ReconnectSeconds - 1) * TowerWorldFixture.TickRate);

        f.Directory.TryEnterWorld(hero.Connection, hero.Record with { WorldId = "tower", PositionX = at.X, PositionY = at.Y })
            .Status.Should().Be(OpStatus.Ok);
        f.Step(2);

        f.WorldOf(hero).Should().BeSameAs(f.Tower);
        f.LastStatus(hero).Phase.Should().Be(TowerPhase.Fighting);
        f.LastStatus(hero).Floor.Should().Be(1);
    }

    [Fact]
    public async Task Disconnect_PastTheGrace_LosesTheRun_AndTheNextLoginIsInSkyhaven()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.EnterAsync(hero);
        f.Directory.LeaveWorld(hero.Connection).Should().BeTrue();

        f.Step((TowerWorldFixture.ReconnectSeconds * TowerWorldFixture.TickRate) + 3);

        f.Monsters().Should().BeEmpty("the arena is freed");
        f.Directory.TryEnterWorld(hero.Connection, hero.Record with { WorldId = "tower", CurrentHealth = 40f }).Status.Should().Be(OpStatus.Ok);
        f.WorldOf(hero).Should().BeSameAs(f.Town);
    }

    [Fact]
    public async Task ServerRestart_ReturnsACharacterSavedInTheTowerToSkyhaven()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.EnterAsync(hero);

        f.Restart();
        f.Directory.TryEnterWorld(hero.Connection, hero.Record with { WorldId = "tower" }).Status.Should().Be(OpStatus.Ok);

        f.WorldOf(hero).Should().BeSameAs(f.Town);
    }

    [Fact]
    public async Task LeavingByAnotherRoute_EndsTheRun_AndNoTransferLeadsIntoTheTower()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        (await f.Directory.SubmitPortalInteractAsync(hero.Connection, "tower", 0, 0)).Status.Should().NotBe(OpStatus.Ok);

        await f.EnterAsync(hero);
        (await f.Directory.SubmitPortalInteractAsync(hero.Connection, "skyhaven", 0, 0)).Status.Should().NotBe(OpStatus.Ok, "an arena has no portal");
        f.Directory.LeaveWorld(hero.Connection).Should().BeTrue();
        // Once nothing is waiting to be saved, the record offered is the one the character enters with.
        await f.Directory.FlushDirtyPersistenceAsync();
        f.Directory.TryEnterWorld(hero.Connection, hero.Record).Status.Should().Be(OpStatus.Ok);
        f.WorldOf(hero).Should().BeSameAs(f.Town);
    }

    [Fact]
    public async Task SeventeenthClimber_IsRefused_UntilAnArenaIsFree()
    {
        using TowerWorldFixture f = new();
        List<TowerWorldFixture.Climber> climbers = [];
        for (int i = 0; i < TowerArenaLayout.ArenaCount; i++)
        {
            climbers.Add(f.Join($"C{i}"));
            await f.EnterAsync(climbers[i]);
        }

        TowerWorldFixture.Climber late = f.Join("Late");
        TowerStatusSnapshot refused = await f.SendAsync(late, WorldAsks.Tower.Enter, 1);
        refused.Error.Should().Be(TowerError.Full);
        f.WorldOf(late).Should().BeSameAs(f.Town);

        _ = await f.SendAsync(climbers[3], WorldAsks.Tower.Leave);
        f.Step(1);

        (await f.SendAsync(late, WorldAsks.Tower.Enter, 1)).Error.Should().Be(TowerError.None);
    }

    [Fact]
    public async Task TwoRunsSideBySide_NeverSeeOrHitEachOther()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber left = f.Join("Left");
        TowerWorldFixture.Climber right = f.Join("Right");
        await f.EnterAsync(left);
        await f.EnterAsync(right);

        // Entity ids repeat between worlds, so only player spawns are compared: in Skyhaven they do see each other.
        int from = f.Sink.Spawns.Count;
        f.Step(TowerWorldFixture.TickRate);
        f.Sink.Spawns.Skip(from).Should().NotContain(s => s.Snapshot.Kind == EntityKind.Player);
        ulong rightId = f.State(right).Session.PlayerNetworkId;
        f.Sink.CombatHits.Should().NotContain(h => h.DefenderNetworkId == rightId && h.AttackerNetworkId == f.State(left).Session.PlayerNetworkId);
        Vector2 a = f.Position(left);
        Vector2 b = f.Position(right);
        Vector2.Distance(a, b).Should().BeGreaterThan(f.Tower.TileSize * TowerArenaLayout.ArenaSize * 2f);
        foreach ((_, _, _, Vector2 monster) in f.Monsters())
        {
            float nearest = Math.Min(Vector2.Distance(monster, a), Vector2.Distance(monster, b));
            nearest.Should().BeLessThan(f.Tower.TileSize * TowerArenaLayout.ArenaSize * 1.5f, "a wave stays in its own arena");
        }

        f.ClearWave();
        f.LastStatus(left).Phase.Should().Be(TowerPhase.Break);
        f.LastStatus(right).Phase.Should().Be(TowerPhase.Break);
    }

    [Fact]
    public async Task Duel_IsRefusedInTheTower()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber first = f.Join();
        TowerWorldFixture.Climber second = f.Join();
        await f.EnterAsync(first);
        await f.EnterAsync(second);

        Task<WorldMutationOutcome> pending = f.Tower.Duels
            .SubmitDuelCommandAsync(first.Connection, DuelAction.Invite, f.State(second).Session.PlayerNetworkId)
            .AsTask();
        f.Step(1);

        WorldMutationOutcome outcome = await pending.ConfigureAwait(true);
        ((DuelResult)outcome.Revision).Should().Be(DuelResult.NotHere);
    }

    [Fact]
    public async Task Claim_PaysAMilestoneOnceAWeek_AndAgainTheNextWeek()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        (await f.ClaimAsync(hero, 5)).Error.Should().Be(TowerError.NotReached);
        await f.Store.SaveHighestFloorAsync(hero.Record.Id, 5);
        TowerBand band = TowerWorldFixture.Economy.Tower!.GetBand(5);
        long gold = f.State(hero).Wallet.Gold;

        TowerStatusSnapshot paid = await f.ClaimAsync(hero, 5);

        paid.Error.Should().Be(TowerError.None);
        paid.ClaimedMask.Should().Be(1);
        f.State(hero).Wallet.Gold.Should().Be(gold + band.Gold);
        Count(f, hero, band.Items[0].ItemId).Should().Be(band.Items[0].Count);
        (await f.ClaimAsync(hero, 5)).Error.Should().Be(TowerError.AlreadyClaimed);
        f.State(hero).Wallet.Gold.Should().Be(gold + band.Gold);

        // 2026-12-28 is a Monday.
        f.Time.Now = new DateTimeOffset(2026, 12, 27, 23, 59, 59, TimeSpan.Zero);
        (await f.ClaimAsync(hero, 5)).Error.Should().Be(TowerError.AlreadyClaimed);
        f.Time.Now = new DateTimeOffset(2026, 12, 28, 0, 0, 0, TimeSpan.Zero);
        (await f.ClaimAsync(hero, 5)).Error.Should().Be(TowerError.None);
        f.State(hero).Wallet.Gold.Should().Be(gold + (band.Gold * 2));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Claim_MarksTheBagForSaving_OnlyWhenItGivesSomething(bool fullBag)
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.Store.SaveHighestFloorAsync(hero.Record.Id, 5);
        InventoryContainer bag = f.State(hero).Inventory;
        for (int i = 0; fullBag && i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (bag.GetSlot(i).IsEmpty)
            {
                bag.SetSlot(i, new ItemSlot(StarterGameCatalog.WoodLog, 99));
            }
        }

        f.State(hero).IsInventoryDirty = false;

        TowerStatusSnapshot claimed = await f.ClaimAsync(hero, 5);

        claimed.Error.Should().Be(fullBag ? TowerError.InventoryFull : TowerError.None);
        f.State(hero).IsInventoryDirty.Should().Be(!fullBag);
    }

    [Theory]
    [InlineData("free", "None slots[5:260x1 8:104x3] gold 1600 diamonds 0 wallet 1 bag marked")]
    [InlineData("one", "InventoryFull slots[] gold 0 diamonds 0 wallet 0 bag unmarked")]
    [InlineData("full", "InventoryFull slots[] gold 0 diamonds 0 wallet 0 bag unmarked")]
    [InlineData("cap", "WalletCapReached slots[] gold 0 diamonds 0 wallet 0 bag unmarked")]
    [InlineData("locked", "BagFrozen slots[] gold 0 diamonds 0 wallet 0 bag unmarked")]
    public async Task Claim_Table(string bag, string expected)
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.Store.SaveHighestFloorAsync(hero.Record.Id, 5);
        PlayerState state = f.State(hero);
        if (bag == "locked")
        {
            PaymentPicture.Lock(f.WorldOf(hero), state);
        }
        else
        {
            Arrange(state, bag);
        }

        PaymentPicture picture = PaymentPicture.Take(state, f.Sink);

        TowerStatusSnapshot claimed = await f.ClaimAsync(hero, 5);
        f.Step(1);

        $"{claimed.Error} {picture.Read()}".Should().Be(expected);
    }

    private static void Arrange(PlayerState state, string bag)
    {
        if (bag == "cap")
        {
            PaymentPicture.FillPurse(state);
        }
        else if (bag != "free")
        {
            PaymentPicture.LeaveFree(state, bag == "one" ? 1 : 0);
        }
    }

    [Fact]
    public async Task Claim_PaidInTheTickARunEnds_PaysOnce_AndEndsTheRunOnce()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber climber = f.Join("Climber");
        TowerWorldFixture.Climber claimer = f.Join("Claimer");
        await f.Store.SaveHighestFloorAsync(claimer.Record.Id, 5);
        await f.EnterAsync(climber);
        long climberGold = f.State(climber).Wallet.Gold;
        long claimerGold = f.State(claimer).Wallet.Gold;
        (await f.SendAsync(climber, WorldAsks.Tower.Leave)).Error.Should().Be(TowerError.None);
        Task<TowerStatusSnapshot> claim = f.SendAsync(claimer, WorldAsks.Tower.Claim, 5);

        f.Step(1);
        f.Town.StepFixedTick();

        (await claim.ConfigureAwait(true)).Error.Should().Be(TowerError.None);
        AssertReturnedAlive(f, climber, TowerEndReason.Left);
        f.State(climber).Wallet.Gold.Should().Be(climberGold);
        f.State(claimer).Wallet.Gold.Should().Be(claimerGold + TowerWorldFixture.Economy.Tower!.GetBand(5).Gold);
        (await f.Store.LoadAsync(claimer.Record.Id)).ClaimedMask.Should().Be(1);
    }

    [Fact]
    public async Task Desk_TellsAndPaysAFloorThatIsNotStoredYet()
    {
        FailingTowerStore store = new() { FailSave = true };
        using TowerWorldFixture f = new(store);
        TowerWorldFixture.Climber hero = f.Join();
        Vector2 atKeeper = f.Position(hero);
        await f.EnterAsync(hero);
        for (int floor = 1; floor <= 5; floor++)
        {
            f.ClimbOneFloor();
        }

        _ = await f.SendAsync(hero, WorldAsks.Tower.Leave);
        f.Step(1);
        f.WorldOf(hero).Should().BeSameAs(f.Town);
        f.MoveInTown(hero, atKeeper);
        (await store.LoadAsync(hero.Record.Id)).HighestFloor.Should().Be(0, "the store takes no floor");

        (await f.SendAsync(hero, WorldAsks.Tower.Query)).HighestFloor.Should().Be(5);
        (await f.ClaimAsync(hero, 5)).Error.Should().Be(TowerError.None);
        (await f.SendAsync(hero, WorldAsks.Tower.Enter, 6)).Error.Should().Be(TowerError.None);
    }

    [Theory]
    [InlineData("cap", TowerError.WalletCapReached)]
    [InlineData("full", TowerError.InventoryFull)]
    [InlineData("locked", TowerError.BagFrozen)]
    public async Task Claim_RefusedByTheTickThatPays_GivesTheMarkBack(string bag, TowerError expected)
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.Store.SaveHighestFloorAsync(hero.Record.Id, 5);
        PlayerState state = f.State(hero);

        Task<TowerStatusSnapshot> claim = f.SendAsync(hero, WorldAsks.Tower.Claim, 5);
        (await f.Store.LoadAsync(hero.Record.Id)).ClaimedMask.Should().Be(1, "the claim is marked before it is paid");
        if (bag == "locked")
        {
            PaymentPicture.Lock(f.WorldOf(hero), state);
        }
        else
        {
            Arrange(state, bag);
        }

        PaymentPicture picture = PaymentPicture.Take(state, f.Sink);
        f.Town.StepFixedTick();
        TowerStatusSnapshot reply = await claim.ConfigureAwait(true);
        f.Step(1);

        reply.Error.Should().Be(expected);
        picture.Read().Should().Be("slots[] gold 0 diamonds 0 wallet 0 bag unmarked");
        (await f.Store.LoadAsync(hero.Record.Id)).ClaimedMask.Should().Be(0);
    }

    [Fact]
    public async Task Claim_TwoRequestsAtOnce_PayOnce()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.Store.SaveHighestFloorAsync(hero.Record.Id, 5);
        long gold = f.State(hero).Wallet.Gold;

        Task<TowerStatusSnapshot> first = f.SendAsync(hero, WorldAsks.Tower.Claim, 5);
        Task<TowerStatusSnapshot> second = f.SendAsync(hero, WorldAsks.Tower.Claim, 5);
        f.Town.StepFixedTick();
        TowerStatusSnapshot[] replies = await Task.WhenAll(first, second);

        replies.Should().ContainSingle(r => r.Error == TowerError.None);
        replies.Should().ContainSingle(r => r.Error == TowerError.AlreadyClaimed);
        f.State(hero).Wallet.Gold.Should().Be(gold + TowerWorldFixture.Economy.Tower!.GetBand(5).Gold);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Claim_WhenTheStoreFails_NeitherPaysNorMarks(bool failOnClaim)
    {
        FailingTowerStore store = new();
        using TowerWorldFixture f = new(store);
        TowerWorldFixture.Climber hero = f.Join();
        await f.Store.SaveHighestFloorAsync(hero.Record.Id, 5);
        long gold = f.State(hero).Wallet.Gold;
        store.FailLoad = !failOnClaim;
        store.FailClaim = failOnClaim;

        (await f.ClaimAsync(hero, 5)).Error.Should().Be(TowerError.Unavailable);

        f.State(hero).Wallet.Gold.Should().Be(gold);
        store.FailLoad = false;
        store.FailClaim = false;
        (await f.ClaimAsync(hero, 5)).Error.Should().Be(TowerError.None);
    }

    [Fact]
    public async Task Claim_WhenTheProgressCannotBeReadAfterPaying_IsAnsweredAsPaid()
    {
        FailingTowerStore store = new() { FailLoadOnceClaimed = true };
        using TowerWorldFixture f = new(store);
        TowerWorldFixture.Climber hero = f.Join();
        await f.Store.SaveHighestFloorAsync(hero.Record.Id, 5);
        long gold = f.State(hero).Wallet.Gold;

        TowerStatusSnapshot reply = await f.ClaimAsync(hero, 5);

        reply.Error.Should().Be(TowerError.None);
        reply.ClaimedMask.Should().Be(1);
        reply.HighestFloor.Should().Be(5);
        f.State(hero).Wallet.Gold.Should().Be(gold + TowerWorldFixture.Economy.Tower!.GetBand(5).Gold);
    }

    [Fact]
    public async Task Claim_AWeekOlderThanTheStoredOne_IsRefused()
    {
        InMemoryTowerStore store = new();
        Guid character = Guid.NewGuid();
        (await store.TryClaimAsync(character, 11, 1)).Should().BeTrue();

        (await store.TryClaimAsync(character, 10, 1)).Should().BeFalse("the week only moves forward");

        (await store.LoadAsync(character)).ClaimedIn(11).Should().Be(1);
    }

    [Fact]
    public async Task AdminMoveOutOfARun_EndsIt_AndTellsTheClient()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.EnterAsync(hero);

        (await f.Directory.Operator.SubmitAdminWorldTransferAsync(hero.Connection, "skyhaven")).Status.Should().Be(OpStatus.Ok);
        f.Step(1);

        f.WorldOf(hero).Should().BeSameAs(f.Town);
        f.Sink.TowerStatuses.Should().ContainSingle(s => s.ConnectionId == hero.Connection && s.Status.Phase == TowerPhase.Ended)
            .Which.Status.EndReason.Should().Be(TowerEndReason.Left);
        f.Monsters().Should().BeEmpty();
    }

    [Fact]
    public async Task AVaultCommitHoldingTheSaves_RefusesAClaimAndANewRun()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.Store.SaveHighestFloorAsync(hero.Record.Id, 5);
        f.State(hero).Wallet.TryCredit(CurrencyKind.Gold, 100L, CurrencyReason.Tower, 0UL).IsOk.Should().BeTrue();
        Vector2 atKeeper = f.Position(hero);
        (int x, int y) = GuildVaultSite.Tile;
        f.MoveInTown(hero, new Vector2((x + 0.5f) * f.Town.TileSize, (y + 1.5f) * f.Town.TileSize));
        GuildVaultTicket ticket = new()
        {
            ConnectionId = hero.Connection,
            CharacterId = hero.Record.Id,
            Action = GuildVaultAction.Donate,
            Gold = 10L,
        };
        Task prepare = f.Town.Features.GuildVault.PrepareAsync(ticket).AsTask();
        f.Town.StepFixedTick();
        await prepare.ConfigureAwait(true);
        ticket.Result.Should().Be(GuildVaultResult.Ok);
        f.MoveInTown(hero, atKeeper);
        long gold = f.State(hero).Wallet.Gold;

        (await f.ClaimAsync(hero, 5)).Error.Should().Be(TowerError.BagFrozen);
        (await f.SendAsync(hero, WorldAsks.Tower.Enter, 1)).Error.Should().Be(TowerError.BagFrozen);

        f.State(hero).Wallet.Gold.Should().Be(gold);
        f.WorldOf(hero).Should().BeSameAs(f.Town);
        (await f.Store.LoadAsync(hero.Record.Id)).ClaimedMask.Should().Be(0);

        Task complete = f.Town.Features.GuildVault.CompleteAsync(ticket, committed: true).AsTask();
        f.Town.StepFixedTick();
        await complete.ConfigureAwait(true);
        (await f.ClaimAsync(hero, 5)).Error.Should().Be(TowerError.None);
    }

    [Fact]
    public async Task Claim_WhenThePlayerWalksAwayBeforeTheTick_TakesTheMarkBack()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.Store.SaveHighestFloorAsync(hero.Record.Id, 5);

        Task<TowerStatusSnapshot> claim = f.SendAsync(hero, WorldAsks.Tower.Claim, 5);
        f.Directory.LeaveWorld(hero.Connection).Should().BeTrue();
        f.Town.StepFixedTick();

        (await claim.ConfigureAwait(true)).Error.Should().NotBe(TowerError.None);
        (await f.Store.LoadAsync(hero.Record.Id)).ClaimedMask.Should().Be(0);
    }

    [Fact]
    public async Task TowerMonsters_PayNothingAndCountForNothing()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.EnterAsync(hero);
        long gold = f.State(hero).Wallet.Gold;
        ulong power = f.State(hero).Power;
        int items = f.State(hero).Inventory.Slots.ToArray().Sum(s => s.Quantity);
        int drops = f.Sink.Spawns.Count(s => s.Snapshot.Kind == EntityKind.LootDrop);

        for (int tick = 0; tick < TowerWorldFixture.FloorSeconds * TowerWorldFixture.TickRate && f.LastStatus(hero).Phase == TowerPhase.Fighting; tick++)
        {
            f.SetHealth(hero, 1_000_000f, 1_000_000f);
            List<(Carbon.Simulation.ECS.Entity Entity, ulong NetworkId, Carbon.Application.World.Actors.NpcActorProfile Profile, Vector2 Position)> monsters = f.Monsters();
            if (monsters.Count > 0)
            {
                Vector2 at = monsters[0].Position;
                f.Kill(monsters[0].Entity);
                f.Tower.EnqueueAttackInput(hero.Connection, monsters[0].NetworkId, at, 2);
            }

            f.Step(1);
        }

        f.Sink.CombatHits.Should().Contain(h => h.IsKilled, "the wave is killed through combat");
        f.LastStatus(hero).Phase.Should().Be(TowerPhase.Break);
        f.State(hero).Wallet.Gold.Should().Be(gold);
        f.State(hero).Power.Should().Be(power);
        f.State(hero).Inventory.Slots.ToArray().Sum(s => s.Quantity).Should().Be(items);
        f.Sink.Spawns.Count(s => s.Snapshot.Kind == EntityKind.LootDrop).Should().Be(drops);
    }

    [Fact]
    public void IdleTower_AddsNoAllocationToItsTick()
    {
        using TowerWorldFixture f = new();
        f.Step(TowerWorldFixture.TickRate * 2);

        AllocationResult result = AllocationProbe.Measure(300, warmupIterations: 30, _ => f.Tower.StepFixedTick());

        result.BytesPerIteration.Should().BeLessThanOrEqualTo(ServerTickAllocationTests.MaxBytesPerTick);
    }

    [Fact]
    public async Task Tower_AndTheWorldItself_AreNotEntered_WhileTheServerCloses()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        f.Directory.Doors.IsClosed = true;

        TowerStatusSnapshot refused = await f.SendAsync(hero, WorldAsks.Tower.Enter, 1);

        refused.Status.Should().Be(OpStatus.Forbidden);
        refused.Error.Should().Be(TowerError.InvalidRequest);
        f.WorldOf(hero).Should().BeSameAs(f.Town);
        FluentActions.Invoking(() => f.Join("Late")).Should().Throw<Xunit.Sdk.XunitException>()
            .WithMessage("*Forbidden*", "a new sign-in does not reach the world");
    }

    private static int Count(TowerWorldFixture f, TowerWorldFixture.Climber climber, uint itemId) =>
        f.State(climber).Inventory.Slots.ToArray().Where(s => s.ItemId == itemId).Sum(s => s.Quantity);

    [Fact]
    public async Task ClearedFloor_IsTheProgressOfTheTowerQuest_NotACountOfClears()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        f.State(hero).Quest = QuestWorldFixture.QuestAt("tower_five");
        await f.EnterAsync(hero);

        f.ClimbOneFloor();
        f.ClimbOneFloor();

        f.State(hero).Quest.Progress.Should().Be(2L);
    }

    [Fact]
    public async Task StoredBest_CountsAtOnceWhenTheQuestIsTaken_AndAgainOnEntry()
    {
        InMemoryTowerStore store = new();
        using TowerWorldFixture f = new(store);
        TowerWorldFixture.Climber hero = f.Join();
        await store.SaveHighestFloorAsync(hero.Record.Id, 12).ConfigureAwait(true);
        f.State(hero).Quest = QuestWorldFixture.QuestAt("tower_ten", accepted: false);

        f.Town.TryAcceptQuest(hero.Connection).Should().Be(OpStatus.Ok);
        await f.Town.QuestBestRead.ConfigureAwait(true);

        f.State(hero).Quest.Progress.Should().Be(10L);

        // A character who comes back with the quest open is told what the store holds by then.
        TowerWorldFixture.Climber back = f.Join("Returner", QuestWorldFixture.QuestAt("tower_fifteen"));
        await f.Town.QuestBestRead.ConfigureAwait(true);
        f.State(back).Quest.Progress.Should().Be(0L, "nothing is stored for this one");
    }

    [Fact]
    public async Task ClearedFloorNotYetStored_CountsForAQuestTakenAfterwards()
    {
        FailingTowerStore store = new() { FailSave = true };
        using TowerWorldFixture f = new(store);
        TowerWorldFixture.Climber hero = f.Join();
        await f.EnterAsync(hero);
        f.ClimbOneFloor();
        f.ClimbOneFloor();
        _ = await f.SendAsync(hero, WorldAsks.Tower.Leave);
        f.Step(1);
        f.State(hero).Quest = QuestWorldFixture.QuestAt("tower_five", accepted: false);

        f.Town.TryAcceptQuest(hero.Connection).Should().Be(OpStatus.Ok);
        await f.Town.QuestBestRead.ConfigureAwait(true);

        f.State(hero).Quest.Progress.Should().Be(2L);
    }

    private static void AssertReturnedAlive(TowerWorldFixture f, TowerWorldFixture.Climber hero, TowerEndReason reason)
    {
        f.Sink.TowerStatuses.Count(s => s.ConnectionId == hero.Connection && s.Status.Phase == TowerPhase.Ended).Should().Be(1);
        f.Sink.TowerStatuses.Single(s => s.ConnectionId == hero.Connection && s.Status.Phase == TowerPhase.Ended).Status.EndReason.Should().Be(reason);
        f.WorldOf(hero).Should().BeSameAs(f.Town, "the player is returned");
        f.State(hero).IsDead.Should().BeFalse();
        f.Health(hero).Current.Should().Be(f.Health(hero).Max);
    }

    private sealed class FailingTowerStore : ITowerStore
    {
        private readonly InMemoryTowerStore _inner = new();

        public bool FailLoad { get; set; }

        public bool FailClaim { get; set; }

        public bool FailSave { get; set; }

        public Task<TowerProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default) =>
            this.FailLoad ? Task.FromException<TowerProgressRecord>(new InvalidOperationException("down")) : _inner.LoadAsync(characterId, ct);

        public Task SaveHighestFloorAsync(Guid characterId, int floor, CancellationToken ct = default) =>
            this.FailSave ? Task.FromException(new InvalidOperationException("down")) : _inner.SaveHighestFloorAsync(characterId, floor, ct);

        /// <summary>The store goes away between a claim and the next read.</summary>
        public bool FailLoadOnceClaimed { get; set; }

        public Task<bool> TryClaimAsync(Guid characterId, int week, int milestoneBit, CancellationToken ct = default)
        {
            this.FailLoad |= this.FailLoadOnceClaimed;
            return this.FailClaim
                ? Task.FromException<bool>(new InvalidOperationException("down"))
                : _inner.TryClaimAsync(characterId, week, milestoneBit, ct);
        }

        public Task ReleaseClaimAsync(Guid characterId, int week, int milestoneBit, CancellationToken ct = default) =>
            _inner.ReleaseClaimAsync(characterId, week, milestoneBit, ct);
    }
}
