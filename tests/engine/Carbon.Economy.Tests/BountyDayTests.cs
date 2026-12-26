// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Items;
using Carbon.Economy.Bounties;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>One day of one hero's board.</summary>
public sealed class BountyDayTests
{
    private static readonly Guid s_hero = new("6f1f6c2e-52a5-4c3b-9d8e-0f5f2b7a1c11");

    private readonly Dealer _dealer = new();

    private BountyDay Loaded(int today = 1, params BountyRow[] rows)
    {
        BountyDay day = new();
        day.Load(s_hero, rows, today, _dealer);
        return day;
    }

    private static List<BountyRow> Changes(BountyDay day)
    {
        List<BountyRow> rows = [];
        day.TakeChanges(rows);
        return rows;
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
    public void Changes_ListTheStampAndHeldContractBeforeTheSlot_AndTheTurnsLast()
    {
        BountyDay day = this.Loaded();
        day.Accept(s_hero, 3, _dealer).Should().BeTrue();

        Changes(day).Select(r => r.SlotIndex).Should().Equal(
            BountyBoardRows.RollStamp, BountyBoardRows.HeldTarget, BountyBoardRows.HeldCount, 3, BountyBoardRows.TurnsUsed);
        day.HasChanges.Should().BeFalse();
        Changes(day).Should().BeEmpty();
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

        List<BountyRow> handedOver = [];

        day.MoveTo(s_hero, today, _dealer, handedOver).Should().Be(moved);

        day.Number.Should().Be(moved ? today : 1);
        day.TurnsUsed.Should().Be(moved ? (byte)0 : (byte)1);
        handedOver.Any(r => r.SlotIndex == BountyBoardRows.TurnsUsed && r.DayNumber == 1 && r.Progress == 1).Should().Be(moved);
    }

    [Fact]
    public void MoveTo_FromABoardAheadOfToday_HandsOverZeroTurnsAndNoStamp()
    {
        BountyDay day = this.Loaded(today: 5);
        day.Accept(s_hero, 0, _dealer).Should().BeTrue();
        day.GiveUp(0).Should().BeTrue();
        List<BountyRow> handedOver = [];

        day.MoveTo(s_hero, 2, _dealer, handedOver).Should().BeTrue();

        handedOver.Should().Contain(new BountyRow(5, BountyBoardRows.TurnsUsed, BountySlotState.Available, 0));
        handedOver.Should().Contain(new BountyRow(5, BountyBoardRows.RollStamp, BountySlotState.Available, 0));
    }

    [Fact]
    public void Load_KeepsTheAcceptedTargetAndCount_AndCountsTurnsTheSlotsShow()
    {
        BountyDay day = this.Loaded(
            today: 9,
            new BountyRow(4, 1, BountySlotState.Accepted, 1),
            new BountyRow(4, BountyBoardRows.HeldTarget, BountySlotState.Available, 77),
            new BountyRow(4, BountyBoardRows.HeldCount, BountySlotState.Available, 6));

        day.Number.Should().Be(4);
        day.TurnsUsed.Should().Be(1);
        day.StandsOn(9).Should().BeTrue();
        (day.Contract(1).TargetId, day.Contract(1).RequiredCount).Should().Be((77, 6));
        day.CountKill(77).Should().Be(BountyKill.Counted);
    }

    [Fact]
    public void Offers_HideWhatAnOpenSlotRolled_AndCapItsGold()
    {
        BountyDay day = this.Loaded();
        day.Accept(s_hero, 0, _dealer).Should().BeTrue();

        BountyContractEntry[] offers = day.Offers(s_hero, 1, goldCap: 3, _dealer);

        offers[0].TargetId.Should().Be(Dealer.Target);
        (offers[1].TargetId, offers[1].RequiredCount, offers[1].CurrentCount).Should().Be((0, 0, 0));
        offers.Should().OnlyContain(o => o.RewardGold == 3 && o.RewardItemId == 0);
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
