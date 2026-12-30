// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Networking.Core;
using Carbon.Economy.Bounties;
using FluentAssertions;
using Xunit;
using F = Carbon.Host.Tests.SaveAtomicityFixture;

namespace Carbon.Host.Tests;

/// <summary>
/// A claimed bounty and its pay are one (ADR-175 D7): whichever way the hero's row is written after the claim, and wherever
/// the server stops, the database holds both or neither.
/// </summary>
public sealed class BountyPayAtomicityTests
{
    private const ulong ConnA = 9911UL;
    private const ulong ConnB = 9912UL;
    private const long StartGold = 1000L;

    // What the two ways that are a commit of their own take from the wallet: the listing fee at a price of 50, and postage.
    private const long ListingFee = 1L;
    private const long Postage = 20L;

    public enum Way
    {
        Save,
        Deal,
        Letter,
        Journey,
        Departure,
    }

    public static TheoryData<Way, int, bool> Runs()
    {
        TheoryData<Way, int, bool> runs = [];
        foreach (Way way in Enum.GetValues<Way>())
        {
            for (int writes = 0; writes <= 3; writes++)
            {
                runs.Add(way, writes, false);
                runs.Add(way, writes, true);
            }
        }

        return runs;
    }

    [Theory]
    [MemberData(nameof(Runs))]
    public async Task Claim_ThenTheRowIsWritten_ThePayAndTheClaimedContractAreSavedTogetherOrNotAtAll(Way way, int writes, bool failsOnce)
    {
        using F f = await F.CreateAsync(bounties: true).ConfigureAwait(true);
        CharacterRecord alda = await f.JoinAsync(ConnA, "Alda", (1, f.Sword, 1)).ConfigureAwait(true);
        _ = await f.JoinAsync(ConnB, "Bren").ConfigureAwait(true);
        int slot = await CompleteAContractAsync(f).ConfigureAwait(true);
        await f.TryFlushAsync().ConfigureAwait(true);

        f.Power.FailsOnce = failsOnce;
        f.Power.WritesLeft = writes;
        long before = Hero(f).Wallet.Gold;
        (await BoardAsync(f, WorldAsks.Bounty.Claim, slot).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        long reward = Hero(f).Wallet.Gold - before;
        reward.Should().BePositive().And.NotBe(ListingFee).And.NotBe(Postage);

        bool wentThrough = await WriteTheRowAsync(f, way).ConfigureAwait(true);
        // The deal and the letter write twice, the world first and then their own commit, and are refused without both. A
        // journey is answered Ok whether or not its save went through (ADR-138).
        bool storeWorks = way is not (Way.Deal or Way.Letter) || writes >= 2;
        wentThrough.Should().Be(storeWorks, "a step that was refused would prove nothing");
        long fee = way == Way.Deal ? ListingFee : way == Way.Letter ? Postage : 0L;
        _ = await PaidAndClaimedAreOneAsync(f, alda.Id, reward, fee).ConfigureAwait(true);

        if (failsOnce)
        {
            await f.TryFlushAsync().ConfigureAwait(true);
            bool claimed = await PaidAndClaimedAreOneAsync(f, alda.Id, reward, fee).ConfigureAwait(true);
            claimed.Should().BeTrue("the store works again, so both are written");
        }
    }

    // What a server that stopped here would find.
    private static async Task<bool> PaidAndClaimedAreOneAsync(F f, Guid hero, long reward, long fee)
    {
        long saved = (await f.SavedRecordAsync(hero).ConfigureAwait(true)).Gold;
        bool claimed = await f.SavedContractAsync(hero).ConfigureAwait(true) is null;
        saved.Should().BeOneOf(StartGold, StartGold - fee, StartGold + reward, StartGold + reward - fee);
        (saved == StartGold + reward || saved == StartGold + reward - fee)
            .Should().Be(claimed, "the pay is there exactly when the contract is claimed (gold {0})", saved);
        return claimed;
    }

    [Fact]
    public async Task Claim_WhileAnOlderBoardIsBeingWritten_IsNotCoveredByIt()
    {
        using F f = await F.CreateAsync(bounties: true).ConfigureAwait(true);
        CharacterRecord alda = await f.JoinAsync(ConnA, "Alda").ConfigureAwait(true);
        int slot = await CompleteAContractAsync(f).ConfigureAwait(true);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Power.BoardGate = release;

        // The completed contract, not yet claimed, is on its way to the store.
        Task older = f.TownWorld.FlushDirtyPersistenceAsync();
        await f.PumpAsync(f.Power.BoardsWaiting.Task).ConfigureAwait(true);
        (await BoardAsync(f, WorldAsks.Bounty.Claim, slot).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        Task paid = f.TownWorld.FlushDirtyPersistenceAsync();
        release.SetResult();
        await f.PumpAsync(Task.WhenAll(older, paid)).ConfigureAwait(true);

        (await f.SavedContractAsync(alda.Id).ConfigureAwait(true)).Should().BeNull("the claim is saved with its pay");
        (await f.SavedRecordAsync(alda.Id).ConfigureAwait(true)).Gold.Should().BeGreaterThan(StartGold);
    }

    [Fact]
    public async Task Claim_BeforeTheWorldIsSaved_WritesNoBoardAlone()
    {
        using F f = await F.CreateAsync(bounties: true).ConfigureAwait(true);
        CharacterRecord alda = await f.JoinAsync(ConnA, "Alda").ConfigureAwait(true);
        int slot = await CompleteAContractAsync(f).ConfigureAwait(true);
        await f.TryFlushAsync().ConfigureAwait(true);

        (await BoardAsync(f, WorldAsks.Bounty.Claim, slot).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);

        // The board still holds the contract: the next save writes both.
        (await f.SavedContractAsync(alda.Id).ConfigureAwait(true)).Should().NotBeNull();
        (await f.SavedRecordAsync(alda.Id).ConfigureAwait(true)).Gold.Should().Be(StartGold);
    }

    private static async Task<bool> WriteTheRowAsync(F f, Way way)
    {
        switch (way)
        {
            case Way.Save:
                await f.TryFlushAsync().ConfigureAwait(true);
                return true;
            case Way.Deal:
                await f.PumpAsync(f.NewAuction().CreateAsync(ConnA, 1, (ushort)f.Sword, 1, 50L).AsTask()).ConfigureAwait(true);
                return f.AuctionSink.Last(ConnA).Result == AuctionResultCode.Ok;
            case Way.Letter:
                return await f.SendLetterAsync(ConnA, "Bren").ConfigureAwait(true) == MailResultCode.Ok;
            case Way.Journey:
                Task<WorldTransferOutcome> journey = f.World.Operator.SubmitAdminWorldTransferAsync(ConnA, "overworld").AsTask();
                await f.PumpAsync(journey).ConfigureAwait(true);
                return (await journey.ConfigureAwait(true)).Status == OpStatus.Ok;
            case Way.Departure:
                f.World.LeaveWorld(ConnA).Should().BeTrue();
                f.Step(1);
                await f.TryFlushAsync().ConfigureAwait(true);
                return true;
            default:
                throw new ArgumentOutOfRangeException(nameof(way));
        }
    }

    private static PlayerState Hero(F f)
    {
        f.TownWorld.Players.TryGetByConnection(ConnA, out PlayerState? state).Should().BeTrue();
        return state!;
    }

    // The first contract of the day that pays gold: accepted, then every kill it asks for.
    private static async Task<int> CompleteAContractAsync(F f)
    {
        await f.TownWorld.BountyBook.Loader.WaitForPendingAsync().ConfigureAwait(true);
        for (int slot = 0; slot < BountyDay.SlotCount; slot++)
        {
            WorldBountyOutcome accepted = await BoardAsync(f, WorldAsks.Bounty.Accept, slot).ConfigureAwait(true);
            accepted.Status.Should().Be(OpStatus.Ok);
            BountyContractEntry entry = accepted.Entries[slot];
            if (f.RewardGold(Hero(f), accepted, slot) > Postage)
            {
                for (int i = 0; i < entry.RequiredCount; i++)
                {
                    f.TownWorld.BountyKills.OnMonsterKilledLocked(Hero(f), entry.TargetId);
                }

                return slot;
            }

            (await BoardAsync(f, WorldAsks.Bounty.Abandon, slot).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        }

        throw new InvalidOperationException("No contract of the day pays enough gold.");
    }

    private static async Task<WorldBountyOutcome> BoardAsync(F f, WorldAsks.Bounty action, int slot)
    {
        AuthoritativeWorld town = f.TownWorld;
        town.Chunks.Buildings.ForcePlaceStructure(f.ChestX, f.ChestY + 1, StructureKind.BountyBoard);
        Task<WorldBountyOutcome> request = town.Bounties.AskBountyAsync(ConnA, action, (byte)slot, f.ChestX, f.ChestY + 1).AsTask();
        await f.PumpAsync(request).ConfigureAwait(true);
        return await request.ConfigureAwait(true);
    }
}
