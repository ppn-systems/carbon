// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Parties;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>Offers that were left on a screen, hid another one or started when they must not.</summary>
public sealed class RiftOfferFaultTests
{
    // The reply goes out after the pushes, so it is what the client's window keeps.
    [Theory]
    [InlineData(2, false, RiftPhase.Ended, RiftEndReason.Cancelled)]
    [InlineData(3, false, RiftPhase.None, RiftEndReason.None)]
    [InlineData(2, true, RiftPhase.None, RiftEndReason.None)]
    public async Task Offer_TheAnswerThatClosesIt_DoesNotShowItAgain(int members, bool agreeWithZonesTaken, RiftPhase phase, RiftEndReason reason)
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party(members == 2 ? ["An", "Binh"] : ["An", "Binh", "Chi"]);
        await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);
        if (agreeWithZonesTaken)
        {
            f.FillZones();
        }

        RiftStatusSnapshot reply = default;
        if (members == 3)
        {
            await f.SendAsync(party[1], WorldAsks.Rift.Agree);
            reply = await f.SendAsync(party[2], WorldAsks.Rift.Decline);
        }
        else
        {
            reply = await f.SendAsync(party[1], agreeWithZonesTaken ? WorldAsks.Rift.Agree : WorldAsks.Rift.Decline);
        }

        reply.Status.Should().Be(Carbon.Contracts.Common.OpStatus.Ok);
        (reply.Phase, reply.EndReason).Should().Be((phase, reason));
    }

    [Fact]
    public async Task Offer_AMemberWhoChangedParty_CanAgreeToTheNewOneAtOnce()
    {
        using RiftWorldFixture f = new();
        Hero[] old = f.Party("An", "Binh", "Chi");
        Hero leader = f.Join("Dung");
        await f.SendAsync(old[0], WorldAsks.Rift.Open, 1);
        f.Parties.Service.Command(old[1].Connection, PartyAction.Leave, null);
        f.Parties.Service.Command(leader.Connection, PartyAction.Invite, "Binh");
        f.Notices.Answer(old[1].Connection, accept: true);
        f.Step(1);
        (await f.SendAsync(leader, WorldAsks.Rift.Open, 1)).Error.Should().Be(RiftError.None);

        RiftStatusSnapshot mine = await f.SendAsync(old[1], WorldAsks.Rift.Query);
        RiftStatusSnapshot agreed = await f.SendAsync(old[1], WorldAsks.Rift.Agree);

        mine.Member0.Should().Be("Dung");
        agreed.Error.Should().Be(RiftError.None);
    }

    [Fact]
    public async Task Offer_WithTwoWhoAgreed_DoesNotStartBehindClosedDoors()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh", "Chi");
        await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);
        await f.SendAsync(party[1], WorldAsks.Rift.Agree);

        f.Directory.Doors.IsClosed = true;
        f.Step(1);
        RiftStatusSnapshot told = f.LastStatus(party[0]);
        f.StepSeconds(RiftWorldFixture.OfferSeconds + 1);

        (told.Phase, told.EndReason).Should().Be((RiftPhase.Ended, RiftEndReason.Cancelled));
        f.Notices.Lines.Count(line => line.Kind == SystemNoticeKind.RiftCancelled).Should().Be(3);
        party.Should().OnlyContain(hero => f.WorldOf(hero) == f.Town);
    }

    [Theory]
    [InlineData("leaves the party")]
    [InlineData("leaves Skyhaven")]
    [InlineData("disconnects")]
    public async Task Offer_WhoIsGoneHasAnswered_SoItStartsWithTheRest(string how)
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh", "Chi");
        await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);
        await f.SendAsync(party[1], WorldAsks.Rift.Agree);
        switch (how)
        {
            case "leaves the party":
                f.Parties.Service.Command(party[2].Connection, PartyAction.Leave, null);
                break;
            case "leaves Skyhaven":
                await f.Directory.Operator.SubmitAdminWorldTransferAsync(party[2].Connection, "overworld");
                break;
            default:
                await f.DisconnectAsync(party[2]);
                break;
        }

        f.Step(1);

        f.WorldOf(party[0]).Should().BeSameAs(f.Rift);
        f.WorldOf(party[1]).Should().BeSameAs(f.Rift);
    }

    [Fact]
    public async Task Offer_WhenTheLeaderLeavesTheParty_IsCancelled()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh", "Chi");
        await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);
        await f.SendAsync(party[1], WorldAsks.Rift.Agree);

        f.Parties.Service.Command(party[0].Connection, PartyAction.Leave, null);
        f.Step(1);

        (f.LastStatus(party[1]).Phase, f.LastStatus(party[1]).EndReason).Should().Be((RiftPhase.Ended, RiftEndReason.Cancelled));
        f.Notices.Lines.Count(line => line.Kind == SystemNoticeKind.RiftCancelled).Should().Be(3);
        (await f.SendAsync(party[2], WorldAsks.Rift.Agree)).Error.Should().Be(RiftError.InvalidRequest);
    }

    // No step between: the answer itself has to see what calls the offer off.
    [Theory]
    [InlineData("the doors close", (int)WorldAsks.Rift.Decline)]
    [InlineData("the leader leaves the party", (int)WorldAsks.Rift.Agree)]
    public async Task Offer_CalledOffInTheTickOfTheLastAnswer_SendsNobodyIn(string what, int lastAsked)
    {
        WorldAsks.Rift last = (WorldAsks.Rift)lastAsked;
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh", "Chi");
        await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);
        await f.SendAsync(party[1], WorldAsks.Rift.Agree);
        if (what == "the doors close")
        {
            f.Directory.Doors.IsClosed = true;
        }
        else
        {
            f.Parties.Service.Command(party[0].Connection, PartyAction.Leave, null);
        }

        RiftStatusSnapshot reply = await f.SendAsync(party[2], last);

        (reply.Phase, reply.EndReason).Should().Be((RiftPhase.Ended, RiftEndReason.Cancelled));
        party.Should().OnlyContain(hero => f.WorldOf(hero) == f.Town);
    }

    [Fact]
    public async Task Offer_EndsOnTheLastTickOfItsTime()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh", "Chi");
        await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);
        await f.SendAsync(party[1], WorldAsks.Rift.Agree);

        f.Step((RiftWorldFixture.OfferSeconds * RiftWorldFixture.TickRate) - 1);
        f.WorldOf(party[0]).Should().BeSameAs(f.Town);
        f.Step(1);

        f.WorldOf(party[0]).Should().BeSameAs(f.Rift);
    }

    [Fact]
    public async Task Tick_WithAnOfferThatWaitsUnchanged_AllocatesNothing()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh", "Chi", "Dung");
        f.Step(30);
        await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);
        await f.SendAsync(party[1], WorldAsks.Rift.Agree);
        Action step = WorldProbe.RiftOfferStep(f.Directory);
        f.Step(10);

        AllocationResult window = AllocationProbe.Measure(30, warmupIterations: 30, _ => step());

        window.Bytes.Should().Be(0, $"{window}");
        (await f.SendAsync(party[2], WorldAsks.Rift.Query)).Phase.Should().Be(RiftPhase.Offer);
    }
}
