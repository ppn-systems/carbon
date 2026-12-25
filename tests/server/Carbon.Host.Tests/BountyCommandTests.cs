// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Bounties;
using Carbon.Application.World.Rift;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Accept, abandon and claim are commands of the world (ADR-017): the tick decides, and the dead do nothing.</summary>
public sealed class BountyCommandTests
{
    [Fact]
    public async Task DeadPlayer_CanNeitherAcceptNorAbandonNorClaim()
    {
        (BountyBoardFixture board, _) = await CompletedAsync().ConfigureAwait(true);
        board.Die();
        long gold = board.Hero.Wallet.Gold;

        foreach (BountyActionKind action in new[] { BountyActionKind.Claim, BountyActionKind.Abandon })
        {
            WorldBountyOutcome refused = await board.ActAsync(action).ConfigureAwait(true);
            refused.Status.Should().Be(OpStatus.Forbidden);
            refused.Entries[0].State.Should().Be(BountySlotState.Completed);
        }

        (await board.ActAsync(BountyActionKind.Accept, 1).ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);
        board.Hero.Wallet.Gold.Should().Be(gold);
    }

    [Fact]
    public async Task Claim_WaitingForTheTickInWhichTheHeroIsDead_IsRefused()
    {
        (BountyBoardFixture board, _) = await CompletedAsync().ConfigureAwait(true);

        Task<WorldBountyOutcome> claim = board.Send(BountyActionKind.Claim);
        claim.IsCompleted.Should().BeFalse("it waits for the tick");
        board.Die();
        board.Step();

        (await claim.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden, "the tick judges, not the request");
    }

    [Fact]
    public async Task TwoClaimsOfOneContract_InOneTick_PayOnce()
    {
        (BountyBoardFixture board, BountyContractTemplate contract) = await CompletedAsync().ConfigureAwait(true);

        Task<WorldBountyOutcome> first = board.Send(BountyActionKind.Claim);
        Task<WorldBountyOutcome> second = board.Send(BountyActionKind.Claim);
        board.Step();

        (await first.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        (await second.ConfigureAwait(true)).Status.Should().Be(OpStatus.Conflict);
        board.Hero.Wallet.Diamonds.Should().Be(contract.RewardDiamonds);
        board.Hero.Inventory.Slots.ToArray().Sum(s => s.ItemId == contract.RewardItemId ? s.Quantity : 0).Should().Be(contract.RewardItemCount);
    }

    [Fact]
    public void RiftLedger_AskedByTwoThreadsOfANewWorld_IsOne()
    {
        for (int round = 0; round < 8; round++)
        {
            using RiftWorldFixture f = new();
            using Barrier together = new(2);
            RiftLedger?[] seen = new RiftLedger?[2];
            Parallel.For(0, 2, new ParallelOptions { MaxDegreeOfParallelism = 2 }, i =>
            {
                _ = together.SignalAndWait(TimeSpan.FromSeconds(10));
                seen[i] = f.Rift.RiftLedger;
            });

            seen[0].Should().NotBeNull().And.BeSameAs(seen[1]);
        }
    }

    // The fixture's first contract: a hunt that pays a ticket.
    private static async Task<(BountyBoardFixture Board, BountyContractTemplate Contract)> CompletedAsync()
    {
        BountyBoardFixture board = new();
        WorldBountyOutcome accepted = await board.ActAsync(BountyActionKind.Accept).ConfigureAwait(true);
        BountyContractTemplate contract = board.Service.GetCharacterContracts(board.HeroId, accepted.DayNumber, turnNumber: 1)[0];
        for (int i = 0; i < contract.RequiredCount; i++)
        {
            board.Kill(contract.TargetId, accepted.DayNumber);
        }

        return (board, contract);
    }
}
