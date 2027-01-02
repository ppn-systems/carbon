// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Abstractions.Social.Vault;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Players;
using Carbon.Combat.Duels;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Economy.Currency;
using Carbon.Economy.Vault;
using Carbon.Items.Containers;
using Carbon.Maps.Tower;
using Carbon.Progression.Achievements;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Xunit;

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
        int count = TowerWorldFixture.Economy.Tower!.HeightOf(1).Monsters;
        f.Monsters().Should().HaveCount(count);
        f.Monsters().Should().OnlyContain(m => m.Profile.Level == 5);
        f.LastStatus(hero).Floor.Should().Be(1);
        f.LastStatus(hero).MonstersLeft.Should().Be((byte)count);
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
    public async Task EveryFifthFloor_HasABoss_AndNoFloorEndsTheRun()
    {
        using TowerWorldFixture f = new();
        AchievementProbe achievements = new();
        f.Tower.Shared.Achievements.Set(achievements.Ledger);
        TowerWorldFixture.Climber hero = f.Join();
        await f.PassedAsync(hero, 25);
        await f.EnterAsync(hero, 26);
        for (int floor = 26; floor < 30; floor++)
        {
            f.Monsters().Should().NotContain(m => m.Profile.Rank == MonsterRank.Boss);
            f.ClimbOneFloor();
        }

        f.Monsters().Should().ContainSingle(m => m.Profile.Rank == MonsterRank.Boss);
        f.Monsters().Should().OnlyContain(m => m.Profile.Level == 34);

        f.ClimbOneFloor();

        f.LastStatus(hero).Floor.Should().Be(31, "there is no top");
        f.LastStatus(hero).Phase.Should().Be(TowerPhase.Fighting);
        f.WorldOf(hero).Should().BeSameAs(f.Tower);
        f.Monsters().Should().NotBeEmpty().And.OnlyContain(m => m.Profile.Level == 35);
        _ = await f.PaidAsync(hero, 30);
        (await f.Store.LoadAsync(hero.Record.Id)).HighestFloor.Should().Be(30);
        (await achievements.CountAsync(hero.Record.Id, AchievementCounter.TowerFloor).ConfigureAwait(true)).Should().Be(30U);
    }

    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(6, 4, false)]
    [InlineData(6, 5, true)]
    [InlineData(26, 30, true)]
    [InlineData(31, 30, true)]
    [InlineData(36, 30, false)]
    [InlineData(2, 30, false)]
    public async Task Checkpoints_AllowStartingOnlyAfterAMilestoneThatWasPassed(int floor, int highest, bool allowed)
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.PassedAsync(hero, highest);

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
        f.Monsters().Should().HaveCount(TowerWorldFixture.Economy.Tower!.HeightOf(1).Monsters);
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
    public async Task PassingAFloor_PaysAtOnce_AndOnlyTheFirstTime()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.PassedAsync(hero, 4);
        await f.EnterAsync(hero, 1);
        long gold = f.State(hero).Wallet.Gold;
        for (int floor = 1; floor <= 4; floor++)
        {
            f.ClimbOneFloor();
        }

        f.ClearWave();
        TowerStatusSnapshot paid = await f.PaidAsync(hero, 5);

        paid.IsHeld.Should().BeFalse();
        paid.Gold.Should().BePositive();
        paid.Items.Should().NotBeEmpty("a fifth floor opens a chest");
        f.State(hero).Wallet.Gold.Should().Be(gold + paid.Gold);
        f.Pays(hero).Should().ContainSingle("floors 1 to 4 were passed before");
        (await f.Store.LoadAsync(hero.Record.Id)).HasWaiting.Should().BeFalse();

        _ = await f.SendAsync(hero, WorldAsks.Tower.Leave);
        f.Step(1);
        f.Restart();
        TowerWorldFixture.Climber back = hero;
        f.Directory.TryEnterWorld(back.Connection, back.Record).Status.Should().Be(OpStatus.Ok);
        f.Town.StepFixedTick();
        await f.EnterAsync(back, 1);
        long after = f.State(back).Wallet.Gold;
        for (int floor = 1; floor <= 5; floor++)
        {
            f.ClimbOneFloor();
        }

        await f.Directory.FlushDirtyPersistenceAsync();
        f.Step(2);
        f.State(back).Wallet.Gold.Should().Be(after, "a floor pays once, also after a restart");
        f.Pays(back).Should().ContainSingle();
    }

    [Fact]
    public async Task APayThatDoesNotFit_WaitsAtTheKeeper_AndOneButtonTakesIt()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.PassedAsync(hero, 4);
        await f.EnterAsync(hero, 1);
        for (int floor = 1; floor <= 4; floor++)
        {
            f.ClimbOneFloor();
        }

        PaymentPicture.LeaveFree(f.State(hero), 0);
        f.ClearWave();
        TowerStatusSnapshot paid = await f.PaidAsync(hero, 5);

        paid.IsHeld.Should().BeTrue();
        paid.Gold.Should().BePositive();
        TowerProgressRecord waiting = await f.Store.LoadAsync(hero.Record.Id);
        waiting.WaitingItems.Should().NotBeEmpty("a full bag loses nothing");
        waiting.WaitingGold.Should().Be(0L, "gold needs no room");

        _ = await f.SendAsync(hero, WorldAsks.Tower.Leave);
        f.Step(1);
        PlayerState state = f.State(hero);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            state.Inventory.SetSlot(i, default);
        }

        f.MoveInTown(hero, new Vector2(-7.5f * 32f, -4.5f * 32f));
        TowerStatusSnapshot claimed = await f.ClaimAsync(hero);

        claimed.Error.Should().Be(TowerError.None);
        foreach (TowerHolding held in waiting.WaitingItems!)
        {
            Count(f, hero, held.ItemId).Should().Be(held.Count);
        }

        (await f.Store.LoadAsync(hero.Record.Id)).HasWaiting.Should().BeFalse();
        (await f.ClaimAsync(hero)).Error.Should().Be(TowerError.NothingWaiting);
    }

    // The climber is told only after what did not fit is written back: the test holds that write.
    [Fact]
    public async Task APayThatDoesNotFit_IsToldOnlyAfterItWaitsInTheStore()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await ClimbedToTheBossWithAFullBagAsync(f, hero);
        TaskCompletionSource reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource open = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<Guid, TowerProgressRecord, Task> write = f.TowerLedger.Write;
        f.TowerLedger.Write = async (characterId, held) =>
        {
            _ = reached.TrySetResult();
            await open.Task.ConfigureAwait(false);
            await write(characterId, held).ConfigureAwait(false);
        };

        f.ClearWave();
        while (!reached.Task.IsCompleted)
        {
            f.Step(1);
            await Task.Yield();
        }

        // A tick sends whatever was said before the write.
        f.Step(1);
        f.Pays(hero).Should().BeEmpty();

        open.SetResult();
        (await f.PaidAsync(hero, 5)).IsHeld.Should().BeTrue();
        (await f.Store.LoadAsync(hero.Record.Id)).WaitingItems.Should().NotBeEmpty();
    }

    [Fact]
    public async Task APayTheStoreRefusesOnce_IsWrittenAtTheNextTry()
    {
        RecordingLogger log = new();
        using TowerWorldFixture f = new(log: log);
        TowerWorldFixture.Climber hero = f.Join();
        await ClimbedToTheBossWithAFullBagAsync(f, hero);
        int writes = 0;
        Func<Guid, TowerProgressRecord, Task> write = f.TowerLedger.Write;
        f.TowerLedger.Write = (characterId, held) => ++writes == 1
            ? Task.FromException(new InvalidOperationException("store down"))
            : write(characterId, held);

        f.ClearWave();

        (await f.PaidAsync(hero, 5)).IsHeld.Should().BeTrue();
        writes.Should().Be(2);
        (await f.Store.LoadAsync(hero.Record.Id)).WaitingItems.Should().NotBeEmpty();
        log.Entries.Should().NotContain(entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task APayTheStoreNeverTakes_IsLoggedForAnOperator()
    {
        RecordingLogger log = new();
        using TowerWorldFixture f = new(log: log);
        TowerWorldFixture.Climber hero = f.Join();
        await ClimbedToTheBossWithAFullBagAsync(f, hero);
        f.TowerLedger.Write = static (_, _) => Task.FromException(new InvalidOperationException("store down"));

        f.ClearWave();
        for (int tick = 0; tick < 2000 && !log.Entries.Any(entry => entry.Level == LogLevel.Error); tick++)
        {
            f.Step(1);
            await Task.Delay(2);
        }

        log.Entries.Where(entry => entry.Level == LogLevel.Error).Select(entry => entry.Line).Should().ContainSingle()
            .Which.Should().Contain(hero.Record.Id.ToString()).And.Contain("floor 5").And.Contain("x1");
        f.Pays(hero).Should().BeEmpty();
    }

    [Theory]
    [InlineData("free", "None slots[5:260x1] gold 1600 diamonds 0 wallet 1 bag marked")]
    [InlineData("full", "InventoryFull slots[] gold 1600 diamonds 0 wallet 1 bag unmarked")]
    [InlineData("cap", "WalletCapReached slots[] gold 0 diamonds 0 wallet 0 bag unmarked")]
    [InlineData("locked", "BagFrozen slots[] gold 0 diamonds 0 wallet 0 bag unmarked")]
    public async Task Claim_Table(string bag, string expected)
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.WaitingAsync(hero, 5, new TowerProgressRecord(0, 1600L, bag == "cap" ? null : [new TowerHolding(260, 1)]));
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

        TowerStatusSnapshot claimed = await f.ClaimAsync(hero);
        f.Step(1);

        $"{claimed.Error} {picture.Read()}".Should().Be(expected);
        TowerProgressRecord left = await f.Store.LoadAsync(hero.Record.Id);
        left.HasWaiting.Should().Be(bag != "free", "nothing is lost");
    }

    private static void Arrange(PlayerState state, string bag)
    {
        if (bag == "cap")
        {
            PaymentPicture.FillPurse(state);
        }
        else if (bag != "free")
        {
            PaymentPicture.LeaveFree(state, 0);
        }
    }

    [Fact]
    public async Task Claim_TwoRequestsAtOnce_PayOnce()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.WaitingAsync(hero, 5, new TowerProgressRecord(0, 500L, null));
        long gold = f.State(hero).Wallet.Gold;

        Task<TowerStatusSnapshot> first = f.SendAsync(hero, WorldAsks.Tower.Claim);
        Task<TowerStatusSnapshot> second = f.SendAsync(hero, WorldAsks.Tower.Claim);
        f.Town.StepFixedTick();
        TowerStatusSnapshot[] replies = await Task.WhenAll(first, second);

        replies.Should().ContainSingle(r => r.Error == TowerError.None);
        replies.Should().ContainSingle(r => r.Error == TowerError.NothingWaiting);
        f.State(hero).Wallet.Gold.Should().Be(gold + 500L);
    }

    [Fact]
    public async Task GoNow_EndsTheRestAtOnce_AndOnlyOnce()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        (await f.SendAsync(hero, WorldAsks.Tower.Next)).Error.Should().Be(TowerError.InvalidRequest, "there is no run");
        await f.EnterAsync(hero);
        (await f.SendAsync(hero, WorldAsks.Tower.Next)).Error.Should().Be(TowerError.NotResting, "the floor is being fought");

        f.ClearWave();
        f.LastStatus(hero).Phase.Should().Be(TowerPhase.Break);
        (await f.SendAsync(hero, WorldAsks.Tower.Next)).Error.Should().Be(TowerError.None);
        f.Step(1);

        f.LastStatus(hero).Phase.Should().Be(TowerPhase.Fighting);
        f.LastStatus(hero).Floor.Should().Be(2);
        (await f.SendAsync(hero, WorldAsks.Tower.Next)).Error.Should().Be(TowerError.NotResting);
        f.Step(1);
        f.LastStatus(hero).Floor.Should().Be(2, "a second press skips nothing");
    }

    [Fact]
    public async Task GoNow_ForAClimberWhoIsAway_IsRefused()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.EnterAsync(hero);
        f.ClearWave();
        f.Directory.LeaveWorld(hero.Connection).Should().BeTrue();

        (await f.SendAsync(hero, WorldAsks.Tower.Next)).Error.Should().Be(TowerError.InvalidRequest);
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
        await f.WaitingAsync(hero, 5, new TowerProgressRecord(0, 40L, null));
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

        (await f.ClaimAsync(hero)).Error.Should().Be(TowerError.BagFrozen);
        (await f.SendAsync(hero, WorldAsks.Tower.Enter, 1)).Error.Should().Be(TowerError.BagFrozen);

        f.State(hero).Wallet.Gold.Should().Be(gold);
        f.WorldOf(hero).Should().BeSameAs(f.Town);
        (await f.Store.LoadAsync(hero.Record.Id)).WaitingGold.Should().Be(40L);

        Task complete = f.Town.Features.GuildVault.CompleteAsync(ticket, committed: true).AsTask();
        f.Town.StepFixedTick();
        await complete.ConfigureAwait(true);
        (await f.ClaimAsync(hero)).Error.Should().Be(TowerError.None);
    }

    [Fact]
    public async Task Claim_WhenThePlayerWalksAwayBeforeTheTick_KeepsItWaiting()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.WaitingAsync(hero, 5, new TowerProgressRecord(0, 40L, null));

        Task<TowerStatusSnapshot> claim = f.SendAsync(hero, WorldAsks.Tower.Claim);
        f.Directory.LeaveWorld(hero.Connection).Should().BeTrue();
        f.Town.StepFixedTick();

        (await claim.ConfigureAwait(true)).Error.Should().NotBe(TowerError.None);
        (await f.Store.LoadAsync(hero.Record.Id)).WaitingGold.Should().Be(40L);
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
        TowerStore store = TestWorld.EphemeralDatabase.Tower;
        using TowerWorldFixture f = new(store);
        TowerWorldFixture.Climber hero = f.Join();
        await f.PassedAsync(hero, 12).ConfigureAwait(true);
        f.State(hero).Quest = QuestWorldFixture.QuestAt("tower_ten", accepted: false);

        f.Town.TryAcceptQuest(hero.Connection).Should().Be(OpStatus.Ok);
        await f.Town.QuestBestRead.ConfigureAwait(true);

        f.State(hero).Quest.Progress.Should().Be(10L);

        // A character who comes back with the quest open is told what the store holds by then.
        TowerWorldFixture.Climber back = f.Join("Returner", QuestWorldFixture.QuestAt("tower_fifteen"));
        await f.Town.QuestBestRead.ConfigureAwait(true);
        f.State(back).Quest.Progress.Should().Be(0L, "nothing is stored for this one");
    }

    private static void AssertReturnedAlive(TowerWorldFixture f, TowerWorldFixture.Climber hero, TowerEndReason reason)
    {
        f.Sink.TowerStatuses.Count(s => s.ConnectionId == hero.Connection && s.Status.Phase == TowerPhase.Ended).Should().Be(1);
        f.Sink.TowerStatuses.Single(s => s.ConnectionId == hero.Connection && s.Status.Phase == TowerPhase.Ended).Status.EndReason.Should().Be(reason);
        f.WorldOf(hero).Should().BeSameAs(f.Town, "the player is returned");
        f.State(hero).IsDead.Should().BeFalse();
        f.Health(hero).Current.Should().Be(f.Health(hero).Max);
    }

    // At the end of the fourth floor with no free slot: the boss floor's bag cannot be held.
    private static async Task ClimbedToTheBossWithAFullBagAsync(TowerWorldFixture f, TowerWorldFixture.Climber hero)
    {
        await f.PassedAsync(hero, 4).ConfigureAwait(false);
        await f.EnterAsync(hero, 1).ConfigureAwait(false);
        for (int floor = 1; floor <= 4; floor++)
        {
            f.ClimbOneFloor();
        }

        PaymentPicture.LeaveFree(f.State(hero), 0);
    }
}
