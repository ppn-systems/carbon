// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Parties.Invitations;
using Carbon.Application.Parties.State;
using Carbon.Contracts.Social.Parties;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-101: what a party, its book of seats and its invitations decide without a gate, a clock or a sink.</summary>
public sealed class PartyRulesTests
{
    private static readonly DateTimeOffset s_noon = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Join_FoundsAPartyLedByTheInviter_AndFillsItToFive()
    {
        PartyBook book = new();
        PartySeat an = Seat(1UL, "An");

        Party party = book.Join(an, Seat(2UL, "Binh"));
        for (ulong i = 3; i <= 5; i++)
        {
            _ = book.Join(an, Seat(i, "M" + i));
        }

        book.Count.Should().Be(1);
        party.LeaderId.Should().Be(an.CharacterId);
        book.SeatRefusal(an.CharacterId).Should().Be(PartyRefusal.Full);
        book.SeatRefusal(party.Seats[1].CharacterId).Should().Be(PartyRefusal.NotLeader);
        book.CanJoin(Guid.NewGuid(), party.Seats[1].CharacterId).Should().BeFalse("the invitee already sits in a party");
    }

    [Fact]
    public void Unseat_OfTheLeader_HandsTheLeadToTheEarliestToJoin()
    {
        PartyBook book = new();
        PartySeat an = Seat(1UL, "An");
        PartySeat binh = Seat(2UL, "Binh");
        Party party = book.Join(an, binh);
        _ = book.Join(an, Seat(3UL, "Chi"));

        book.Unseat(party, 0);

        party.TrySucceed(an.CharacterId).Should().BeTrue();
        party.LeaderId.Should().Be(binh.CharacterId);
        party.TrySucceed(an.CharacterId).Should().BeFalse("the leader is somebody else now");
        book.IsSeated(an.CharacterId).Should().BeFalse();
    }

    [Fact]
    public void Dissolve_FreesEverySeat()
    {
        PartyBook book = new();
        PartySeat an = Seat(1UL, "An");
        Party party = book.Join(an, Seat(2UL, "Binh"));

        book.Dissolve(party);

        book.Count.Should().Be(0);
        book.Exists(party.Id).Should().BeFalse();
        book.IsSeated(an.CharacterId).Should().BeFalse();
    }

    [Fact]
    public void HasLapsed_OnlyOnceTheHeldSeatOfAnAbsentMemberRunsOut()
    {
        PartySeat seat = Seat(1UL, "An");
        seat.HasLapsed(s_noon).Should().BeFalse("the member is here");

        seat.Hold(s_noon.AddSeconds(300));

        seat.HasLapsed(s_noon.AddSeconds(299)).Should().BeFalse();
        seat.HasLapsed(s_noon.AddSeconds(300)).Should().BeTrue();
    }

    [Fact]
    public void TakeLootTurn_CountsOneByOne()
    {
        Party party = new(1L, Guid.NewGuid());

        party.TakeLootTurn().Should().Be(0);
        party.TakeLootTurn().Should().Be(1);
        party.TakeLootTurn().Should().Be(2);
    }

    [Fact]
    public void TryOpen_RefusesASecondInvitationWhileTheFirstIsOpen_AndTryTakeIgnoresAnExpiredOne()
    {
        PartyInvitations invitations = new(TimeSpan.FromSeconds(60));
        Guid an = Guid.NewGuid();
        Guid binh = Guid.NewGuid();

        invitations.TryOpen(an, binh, s_noon).Should().BeTrue();
        invitations.TryOpen(an, binh, s_noon.AddSeconds(59)).Should().BeFalse();
        invitations.TryTake(an, binh, s_noon.AddSeconds(60)).Should().BeFalse("it ran out");
        invitations.TryOpen(an, binh, s_noon.AddSeconds(61)).Should().BeTrue();
        invitations.TryTake(an, binh, s_noon.AddSeconds(62)).Should().BeTrue();
        invitations.TryTake(an, binh, s_noon.AddSeconds(62)).Should().BeFalse("an invitation is answered once");
    }

    private static PartySeat Seat(ulong connection, string name)
    {
        PartySeat seat = new() { CharacterId = Guid.NewGuid() };
        seat.Claim(connection, name);
        return seat;
    }
}
