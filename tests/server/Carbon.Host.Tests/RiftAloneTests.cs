// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Items.Rift;
using Carbon.Maps.Rift;
using FluentAssertions;
using Xunit;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>A rift for one, end to end (ADR-189).</summary>
public sealed class RiftAloneTests
{
    [Fact]
    public async Task SomeoneInNoParty_SeesBothRules_Enters_ClearsFourRooms_AndIsPaidOnce()
    {
        using RiftWorldFixture f = new();
        Hero hero = f.Join("Solo");
        f.State(hero).Quest = QuestWorldFixture.QuestAt("together_rift_one");

        RiftStatusSnapshot offer = await f.SendAsync(hero, WorldAsks.Rift.Open, 1);

        offer.Phase.Should().Be(RiftPhase.Offer);
        offer.MemberCount.Should().Be(1);
        offer.AgreedMask.Should().Be(0, "opening does not agree");
        offer.FirstModifier.Should().NotBe(RiftModifier.None);
        offer.SecondModifier.Should().NotBe(offer.FirstModifier).And.NotBe(RiftModifier.None);
        f.Step(3);
        f.WorldOf(hero).Should().BeSameAs(f.Town, "nothing starts by itself");

        await f.SendAsync(hero, WorldAsks.Rift.Agree);
        f.Step(3);
        f.WorldOf(hero).Should().BeSameAs(f.Rift);
        f.LastStatus(hero).Phase.Should().Be(RiftPhase.Run);
        f.LastStatus(hero).MemberCount.Should().Be(1);
        long gold = f.State(hero).Wallet.Gold;
        f.Win();

        long reward = RiftWorldFixture.Economy.Rift!.GetGold(1, RiftWorldFixture.BonusSecondsLeft);
        f.WorldOf(hero).Should().BeSameAs(f.Town);
        f.State(hero).Wallet.Gold.Should().Be(gold + reward);
        f.State(hero).Quest.Progress.Should().Be(1L);
        f.LastStatus(hero).Shards.Should().Be((byte)(RiftRules.ShardsFor(1) + RiftRules.FirstClearShards));
        (await f.Store.LoadAsync(hero.Record.Id)).Should().Match<RiftProgressRecord>(r => r.BestTier == 1 && r.Taken == 1);
        f.Step(30);
        f.State(hero).Wallet.Gold.Should().Be(gold + reward, "once");
    }

    [Fact]
    public async Task AnOfferForOne_ThatRunsOut_IsOver_AndThePairIsHeld()
    {
        using RiftWorldFixture f = new();
        Hero hero = f.Join("Solo");
        RiftStatusSnapshot first = await f.SendAsync(hero, WorldAsks.Rift.Open, 1);

        f.StepSeconds(RiftWorldFixture.OfferSeconds + 1);

        f.WorldOf(hero).Should().BeSameAs(f.Town);
        f.LastStatus(hero).Phase.Should().Be(RiftPhase.Ended);
        f.LastStatus(hero).EndReason.Should().Be(RiftEndReason.Cancelled);
        (await f.SendAsync(hero, WorldAsks.Rift.Agree)).Error.Should().Be(RiftError.InvalidRequest);
        for (int i = 0; i < 6; i++)
        {
            RiftStatusSnapshot again = await f.SendAsync(hero, WorldAsks.Rift.Open, 1);
            (again.FirstModifier, again.SecondModifier).Should().Be((first.FirstModifier, first.SecondModifier));
            await f.SendAsync(hero, WorldAsks.Rift.Decline);
        }
    }

    [Fact]
    public async Task AnOfferForOne_FollowsANewConnection_AndIsStillAgreedTo()
    {
        using RiftWorldFixture f = new();
        Hero hero = f.Join("Solo");
        await f.SendAsync(hero, WorldAsks.Rift.Open, 1);

        CharacterRecord saved = await f.DisconnectAsync(hero);
        f.Step(2);
        Hero back = f.Join("Solo", saved);

        f.LastStatus(back).Phase.Should().Be(RiftPhase.Offer, "the offer follows the new connection");
        (await f.SendAsync(back, WorldAsks.Rift.Agree)).Error.Should().Be(RiftError.None);
        f.Step(3);
        f.WorldOf(back).Should().BeSameAs(f.Rift);
    }

    [Fact]
    public async Task ALeaderWithACompanionElsewhere_GoesAlone()
    {
        using RiftWorldFixture f = new();
        Hero away = f.Join("Away");
        await f.StartAsync([away]);
        Hero leader = f.Join("Lead");
        f.Parties.Service.Command(leader.Connection, PartyVerb.Invite, "Away");
        f.Notices.Answer(away.Connection, accept: true);
        f.Step(2);

        RiftStatusSnapshot offer = await f.SendAsync(leader, WorldAsks.Rift.Open, 1);

        offer.MemberCount.Should().Be(1);
        offer.AgreedMask.Should().Be(0);
        await f.SendAsync(leader, WorldAsks.Rift.Agree);
        f.Step(3);
        f.WorldOf(leader).Should().BeSameAs(f.Rift);
        f.WorldOf(away).Should().BeSameAs(f.Rift);
        RoomOf(f, leader).Zone.Should().NotBe(RoomOf(f, away).Zone, "each keeps their own run");
    }

    [Fact]
    public async Task ALeaderWithACompanionHereWhoDeclines_IsNotSentInAlone()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);

        await f.SendAsync(party[1], WorldAsks.Rift.Decline);
        f.StepSeconds(RiftWorldFixture.OfferSeconds + 1);

        party.Should().OnlyContain(h => f.WorldOf(h) == f.Town);
        f.LastStatus(party[0]).EndReason.Should().Be(RiftEndReason.Cancelled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task JoiningAParty_WhileTheOfferForOneWaits_EndsIt(bool answeredBeforeTheNextTick)
    {
        using RiftWorldFixture f = new();
        Hero hero = f.Join("Solo");
        Hero host = f.Join("Host");
        await f.SendAsync(hero, WorldAsks.Rift.Open, 1);
        f.Parties.Service.Command(host.Connection, PartyVerb.Invite, "Solo");
        f.Notices.Answer(hero.Connection, accept: true);

        if (!answeredBeforeTheNextTick)
        {
            f.Step(2);
            f.LastStatus(hero).EndReason.Should().Be(RiftEndReason.Cancelled);
        }

        RiftStatusSnapshot reply = await f.SendAsync(hero, WorldAsks.Rift.Agree);

        reply.Phase.Should().NotBe(RiftPhase.Offer);
        f.Step(3);
        f.WorldOf(hero).Should().BeSameAs(f.Town);
    }

    [Fact]
    public async Task ARunForOne_IsNotEndedOrJoinedByWhatHappensToAParty()
    {
        using RiftWorldFixture f = new();
        Hero hero = f.Join("Solo");
        await f.StartAsync([hero]);
        Hero host = f.Join("Host");
        f.Parties.Service.Command(host.Connection, PartyVerb.Invite, "Solo");
        f.Notices.Answer(hero.Connection, accept: true);
        f.Step(2);
        f.WorldOf(hero).Should().BeSameAs(f.Rift);
        f.LastStatus(hero).MemberCount.Should().Be(1);
        f.Parties.Service.Command(host.Connection, PartyVerb.Disband, null);
        f.StepSeconds(2);

        f.WorldOf(hero).Should().BeSameAs(f.Rift);
        f.LastStatus(hero).Phase.Should().Be(RiftPhase.Run);
        f.Win();
        f.LastStatus(hero).EndReason.Should().Be(RiftEndReason.Completed);
    }

    [Fact]
    public async Task OneWhoDisconnects_AndReturnsInTime_IsBackInTheirRun()
    {
        using RiftWorldFixture f = new();
        Hero hero = f.Join("Solo");
        await f.StartAsync([hero]);
        CharacterRecord saved = await f.DisconnectAsync(hero);
        f.StepSeconds(2);

        Hero back = f.Join("Solo", saved);
        f.Step(3);

        f.WorldOf(back).Should().BeSameAs(f.Rift);
        f.LastStatus(back).Phase.Should().Be(RiftPhase.Run);
    }

    [Fact]
    public async Task OneWhoDoesNotReturn_FreesTheZoneAtOnce()
    {
        using RiftWorldFixture f = new();
        Hero gone = f.Join("Gone");
        await f.StartAsync([gone]);
        int zone = RoomOf(f, gone).Zone;
        _ = await f.DisconnectAsync(gone);
        f.StepSeconds(RiftWorldFixture.ReconnectSeconds + 2);

        Hero next = f.Join("Next");
        await f.StartAsync([next]);

        RoomOf(f, next).Zone.Should().Be(zone);
    }

    private static (int Zone, int Room) RoomOf(RiftWorldFixture f, Hero hero)
    {
        Vector2 position = f.Position(hero);
        RiftArenaLayout.TryGetRoom((int)MathF.Floor(position.X / 32f), (int)MathF.Floor(position.Y / 32f), out int zone, out int room).Should().BeTrue();
        return (zone, room);
    }
}
