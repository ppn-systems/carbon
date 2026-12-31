// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Application.World.Rift.Offers;
using Carbon.Application.World.Rift.Runs;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Items.Rift;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What an offer of a rift comes to, without a world.</summary>
public sealed class RiftOfferRuleTests
{
    private const ulong Deadline = 100UL;
    private const int Asked = 5;

    private static readonly Guid[] s_ids = [.. Enumerable.Range(1, Asked).Select(i => new Guid(i, 0, 0, [0, 0, 0, 0, 0, 0, 0, 0]))];

    // Each thing that can happen to the last member, with nobody but the leader, one, two or four others' yes, in time or not.
    [Theory]
    [InlineData("nothing", 1, false, "Wait")]
    [InlineData("nothing", 2, false, "Wait")]
    [InlineData("nothing", 4, false, "Start")]
    [InlineData("nothing", 1, true, "Over")]
    [InlineData("nothing", 2, true, "Start")]
    [InlineData("nothing", 4, true, "Start")]
    [InlineData("agrees", 0, false, "Wait")]
    [InlineData("agrees", 1, false, "Wait")]
    [InlineData("agrees", 4, false, "Start")]
    [InlineData("agrees", 0, true, "Over")]
    [InlineData("agrees", 1, true, "Start")]
    [InlineData("declines", 2, false, "Wait")]
    [InlineData("declines", 4, false, "Start")]
    [InlineData("declines", 0, true, "Over")]
    [InlineData("declines", 2, true, "Start")]
    [InlineData("gone", 2, false, "Wait")]
    [InlineData("gone", 0, true, "Over")]
    [InlineData("gone", 2, true, "Start")]
    [InlineData("back", 2, false, "Wait")]
    [InlineData("back", 1, true, "Over")]
    public void Judge_AfterOneThingHappens(string what, int yes, bool timeUp, string expected)
    {
        // The leader's yes is the first; the last member is the one things happen to.
        RiftOffer offer = Offer();
        for (int i = 0; i < yes; i++)
        {
            offer.Agree(s_ids[i], Connection(i));
        }

        Apply(offer, what, Asked - 1);

        offer.Judge(timeUp ? Deadline : Deadline - 1UL).Decision.ToString().Should().Be(expected);
    }

    [Fact]
    public void Judge_WhenEveryoneWhoCanAnswerHas_DoesNotWaitForTheTime()
    {
        RiftOffer offer = Offer();
        offer.Agree(s_ids[0], Connection(0));
        offer.Agree(s_ids[1], Connection(1));
        offer.Decline(s_ids[2], Connection(2));
        offer.Seen(s_ids[3], 0UL);
        offer.Judge(0UL).Decision.Should().Be(RiftDecision.Wait);

        offer.Seen(s_ids[4], 0UL);

        offer.Judge(0UL).Decision.Should().Be(RiftDecision.Start);
    }

    [Fact]
    public void Judge_WithOneYes_AndNobodyLeftToAnswer_IsOver()
    {
        RiftOffer offer = Offer();
        offer.Agree(s_ids[0], Connection(0));
        for (int i = 1; i < Asked; i++)
        {
            offer.Seen(s_ids[i], 0UL);
        }

        offer.Judge(0UL).Should().Be(new RiftVerdict(RiftDecision.Over, RiftEndReason.Cancelled));
    }

    [Fact]
    public void Judge_WaitsForALeaderWhoIsGone()
    {
        RiftOffer offer = Offer();
        offer.Seen(s_ids[0], 0UL);
        for (int i = 1; i < 4; i++)
        {
            offer.Agree(s_ids[i], Connection(i));
        }

        offer.Seen(s_ids[4], 0UL);

        offer.Judge(0UL).Decision.Should().Be(RiftDecision.Wait);
    }

    [Fact]
    public void Verdict_StandsOnce()
    {
        RiftOffer offer = Offer();
        offer.Decline(s_ids[0], Connection(0));
        offer.Judge(0UL).Should().Be(new RiftVerdict(RiftDecision.Over, RiftEndReason.Cancelled));

        offer.CallOff(RiftEndReason.PartyDisbanded);
        for (int i = 0; i < Asked; i++)
        {
            offer.Agree(s_ids[i], Connection(i));
        }

        offer.Judge(0UL).Should().Be(new RiftVerdict(RiftDecision.Over, RiftEndReason.Cancelled));
    }

    [Fact]
    public void Seen_OnAnotherConnection_TakesTheYesBack()
    {
        RiftOffer offer = Offer();
        offer.Agree(s_ids[1], Connection(1));
        offer.Seen(s_ids[1], Connection(1));
        offer[1].HasAgreed.Should().BeTrue();

        offer.Seen(s_ids[1], 900UL);

        offer[1].HasAgreed.Should().BeFalse();
        offer[1].ConnectionId.Should().Be(900UL);
    }

    private static ulong Connection(int index) => 700UL + (ulong)index;

    private static RiftOffer Offer() => new(
        RiftGroup.OfParty(1L), s_ids[0], 1, (RiftModifier.Swift, RiftModifier.Volatile), Deadline,
        [.. s_ids.Select((id, i) => new RiftCandidate(id, $"m{i}", Connection(i)))], 1L);

    private static void Apply(RiftOffer offer, string what, int index)
    {
        switch (what)
        {
            case "agrees":
                offer.Agree(s_ids[index], Connection(index));
                break;
            case "declines":
                offer.Decline(s_ids[index], Connection(index));
                break;
            case "gone":
                offer.Seen(s_ids[index], 0UL);
                break;
            case "back":
                offer.Agree(s_ids[index], Connection(index));
                offer.Seen(s_ids[index], 900UL);
                break;
            default:
                break;
        }
    }
}
