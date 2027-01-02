// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Economy.Bounties;
using Carbon.Economy.Config;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>One day of one hero's board.</summary>
public sealed class BountyDayTests
{
    private static readonly Guid s_hero = new("6f1f6c2e-52a5-4c3b-9d8e-0f5f2b7a1c11");

    private readonly Dealer _dealer = new();

    private BountyDay Loaded(int today = 1, BountyBoardState? stored = null)
    {
        BountyDay day = new();
        day.Load(s_hero, stored, today, _dealer);
        return day;
    }

    [Fact]
    public void Accept_UsesATurn_AndOnlyOneContractIsHeld()
    {
        BountyDay day = this.Loaded();

        day.Accept(s_hero, 0, _dealer).Should().BeTrue();
        day.Accept(s_hero, 1, _dealer).Should().BeFalse("one contract at a time");

        day.TurnsUsed.Should().Be(1);
        day.HoldsContract.Should().BeTrue();
        day.GiveUp(0).Should().BeTrue();
        day.GiveUp(0).Should().BeFalse();
        day.TurnsUsed.Should().Be(1, "the turn stays spent");
    }

    [Fact]
    public void Accept_StopsAtTheLastTurn()
    {
        BountyDay day = this.Loaded();
        for (int turn = 0; turn < BountyDay.MaxTurns; turn++)
        {
            day.Accept(s_hero, 0, _dealer).Should().BeTrue();
            day.GiveUp(0).Should().BeTrue();
        }

        day.Accept(s_hero, 0, _dealer).Should().BeFalse();
    }

    [Fact]
    public void Kills_CompleteTheContract_AndOnlyACompletedOneIsClaimed()
    {
        BountyDay day = this.Loaded();
        day.Accept(s_hero, 2, _dealer).Should().BeTrue();

        day.Claim(2).Should().BeFalse();
        day.CountKill(999).Should().Be(BountyKill.None);
        day.CountKill(Dealer.Target).Should().Be(BountyKill.Counted);
        day.CountKill(Dealer.Target).Should().Be(BountyKill.Completed);
        day.CountKill(Dealer.Target).Should().Be(BountyKill.None);
        day.Claim(2).Should().BeTrue();
        day.StateOf(2).Should().Be(BountySlotState.Available);
    }

    [Fact]
    public void State_IsTheDayTheStampTheTurnsAndTheHeldContract()
    {
        BountyDay day = this.Loaded();
        day.HasChanges.Should().BeFalse("a new board is as good as none");
        day.Accept(s_hero, 3, _dealer).Should().BeTrue();
        day.CountKill(Dealer.Target).Should().Be(BountyKill.Counted);

        day.HasChanges.Should().BeTrue();
        day.TakeState().Should().Be(new BountyBoardState(1, 7, 1, new BountyHeldContract(3, Dealer.Target, 2, 1)));
        day.HasChanges.Should().BeFalse();
        day.KeepUnsaved();
        day.HasChanges.Should().BeTrue();
        day.GiveUp(3).Should().BeTrue();
        day.TakeState().Should().Be(new BountyBoardState(1, 7, 1, null));
    }

    // stored day, held, today -> day shown, turns, moved on later
    [Theory]
    [InlineData(4, true, 9, 4, 2)]
    [InlineData(9, true, 4, 9, 2)]
    [InlineData(4, false, 4, 4, 2)]
    [InlineData(4, false, 9, 9, 0)]
    [InlineData(9, false, 4, 4, 0)]
    public void Load_TakesTheStoredBoard_OnlyWhileItStandsOnToday(int stored, bool held, int today, int shown, int turns)
    {
        BountyDay day = this.Loaded(today, new BountyBoardState(stored, 3, 2, held ? new BountyHeldContract(1, 77, 6, 1) : null));

        (day.Number, (int)day.TurnsUsed, day.HoldsContract).Should().Be((shown, turns, held));
        day.HasChanges.Should().BeFalse();
    }

    [Theory]
    [InlineData(1, BountySlotState.Accepted)]
    [InlineData(6, BountySlotState.Completed)]
    public void Load_KeepsTheAcceptedTargetCountAndProgress_AndFinishedIsProgressThatReachedTheCount(int progress, BountySlotState state)
    {
        BountyDay day = this.Loaded(stored: new BountyBoardState(1, 3, 1, new BountyHeldContract(1, 77, 6, (ushort)progress)));

        (day.Contract(1).TargetId, day.Contract(1).RequiredCount).Should().Be((77, 6));
        day.StateOf(1).Should().Be(state);
        day.StateOf(0).Should().Be(BountySlotState.Available);
        day.CountKill(77).Should().Be(state == BountySlotState.Completed ? BountyKill.None : BountyKill.Counted);
    }

    [Theory]
    [InlineData(false, 2, true)]
    [InlineData(true, 2, false)]
    [InlineData(false, 1, false)]
    public void MoveTo_StartsTheDayOfTodayOnlyWithoutAHeldContract(bool held, int today, bool moved)
    {
        BountyDay day = this.Loaded();
        day.Accept(s_hero, 0, _dealer).Should().BeTrue();
        if (!held)
        {
            day.GiveUp(0).Should().BeTrue();
        }

        _ = day.TakeState();

        day.MoveTo(s_hero, today, _dealer).Should().Be(moved);

        day.Number.Should().Be(moved ? today : 1);
        day.TurnsUsed.Should().Be(moved ? (byte)0 : (byte)1);
        day.HasChanges.Should().BeFalse("a day without a contract needs no row");
    }

    [Fact]
    public void MoveTo_FromABoardAheadOfToday_HasToBeSaved()
    {
        BountyDay day = this.Loaded(today: 5);
        day.Accept(s_hero, 0, _dealer).Should().BeTrue();
        day.GiveUp(0).Should().BeTrue();
        _ = day.TakeState();

        day.MoveTo(s_hero, 2, _dealer).Should().BeTrue();

        day.HasChanges.Should().BeTrue("the stored day 5 comes round again");
        day.TakeState().Should().Be(new BountyBoardState(2, 7, 0, null));
    }

    [Fact]
    public void Offers_HideWhatAnOpenSlotRolled_AndCapItsGold()
    {
        BountyDay day = this.Loaded();
        day.Accept(s_hero, 0, _dealer).Should().BeTrue();

        // Stage 1 with a factor of each rank: 3 for the first, one more for each after it.
        BountyConfig limits = new() { GoldPerStage = 1, GoldRankFactors = [3, 4, 5, 6, 7, 8, 9, 10] };
        BountyContractEntry[] offers = day.Offers(s_hero, 1, limits, stage: 1, _dealer);

        offers[0].TargetId.Should().Be(Dealer.Target);
        (offers[1].TargetId, offers[1].RequiredCount, offers[1].CurrentCount).Should().Be((0, 0, 0));
        offers.Select(o => o.RewardGold).Should().Equal(3, 4, 5, 6, 7, 8, 9, 10);
        offers.Should().OnlyContain(o => o.RewardItemId == 0);
    }

    private sealed class Dealer : IBountyDealer
    {
        public const ushort Target = 11;

        public ushort StampFor(int dayNumber) => 7;

        public void FillCharacterContracts(Guid characterId, int dayNumber, int turnNumber, ushort stamp, Span<BountyContractTemplate> destination)
        {
            for (int i = 0; i < destination.Length; i++)
            {
                destination[i] = new BountyContractTemplate(BountyObjectiveKind.KillOverworldMonster, Target, 2, 50, 0, 0);
            }
        }

        public BountyContractTemplate AsAccepted(int slot, BountyContractTemplate rolled, ushort targetId, ushort requiredCount) =>
            rolled with { TargetId = targetId, RequiredCount = requiredCount };
    }
}
