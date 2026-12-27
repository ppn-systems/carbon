// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Parties;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-101 D1, D2, D7: invites, leadership, held seats and member vitals.</summary>
public sealed class PartyTests
{
    [Fact]
    public async Task Invite_Accepted_BothSeeTheRosterAndTheInviterLeads()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh");

        game.Members(party[1]).Should().Equal("An", "Binh");
        game.Leader(party[1]).Should().Be("An");
    }

    [Fact]
    public async Task Invite_AnsweredAfterSixtySeconds_DoesNothing()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong an = await game.EnterAsync("An");
        ulong binh = await game.EnterAsync("Binh");
        game.Invite(an, binh);

        game.Game.Time.Now += TimeSpan.FromSeconds(60);
        game.Notices.Answer(binh, accept: true);

        game.Parties.Roster.Count.Should().Be(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Invite_WhenEitherBlockedTheOther_IsRefused(bool inviterBlocks)
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong an = await game.EnterAsync("An");
        ulong binh = await game.EnterAsync("Binh");
        _ = game.Blocks.Blocked.Add(inviterBlocks ? (an, "Binh") : (binh, "An"));

        game.Invite(an, binh);

        game.Notices.Offers.Should().Be(0);
        Refusals(game, an).Should().Equal(("Binh", PartyRefusal.Unavailable));
    }

    [Fact]
    public async Task Refusals_SayWhy_AndABlockReadsLikeAPartyElsewhere()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh", "Chi", "Dung", "Em");
        ulong loner = await game.EnterAsync("Giang");

        game.Parties.Service.Command(loner, PartyAction.Leave, null);
        game.Invite(loner, party[1]);
        game.Parties.Service.Command(party[1], PartyAction.Disband, null);
        game.Parties.Service.Command(party[0], PartyAction.Kick, "Giang");
        game.Parties.Service.Command(party[0], PartyAction.Promote, "An");
        game.Invite(party[0], loner);
        game.Invite(party[1], loner);

        Refusals(game, loner).Should().Equal((string.Empty, PartyRefusal.NoParty), ("Binh", PartyRefusal.Unavailable));
        Refusals(game, party[1]).Should().Equal((string.Empty, PartyRefusal.NotLeader), ("Giang", PartyRefusal.NotLeader));
        Refusals(game, party[0]).Should().Equal(("Giang", PartyRefusal.NotMember), ("An", PartyRefusal.Self), ("Giang", PartyRefusal.Full));
    }

    [Fact]
    public async Task Party_HoldsFive_AndASixthIsRefused()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh", "Chi", "Dung", "Em");
        ulong sixth = await game.EnterAsync("Giang");

        game.Invite(party[0], sixth);

        game.Members(party[0]).Should().HaveCount(5);
        game.Notices.Offers.Should().Be(4);
    }

    [Fact]
    public async Task Leader_Leaving_HandsOverToTheEarliestToJoin_AndPromoteAndKickAreTheLeaders()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh", "Chi", "Dung");

        game.Parties.Service.Command(party[0], PartyAction.Leave, null);
        game.Leader(party[2]).Should().Be("Binh");
        game.Parties.Service.Command(party[2], PartyAction.Kick, "Dung");
        game.Members(party[1]).Should().Equal("Binh", "Chi", "Dung");
        game.Parties.Service.Command(party[1], PartyAction.Promote, "Dung");
        game.Leader(party[1]).Should().Be("Dung");
        game.Parties.Service.Command(party[3], PartyAction.Kick, "Chi");

        game.Members(party[1]).Should().Equal("Binh", "Dung");
        game.Members(party[2]).Should().BeEmpty();
    }

    [Fact]
    public async Task Disband_LeavesEveryoneWithoutAParty()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh", "Chi");

        game.Parties.Service.Command(party[0], PartyAction.Disband, null);

        game.Parties.Roster.Count.Should().Be(0);
        party.Should().OnlyContain(c => game.Members(c).Length == 0);
    }

    [Fact]
    public async Task Reconnect_WithinFiveMinutes_ReturnsToTheSeat_InOneParty()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh", "Chi");
        CharacterRecord record = await game.DisconnectAsync(party[1]);
        game.Sink.Statuses[party[0]].Members.Select(static m => m.IsOnline).Should().Equal(true, false, true);

        game.Game.Time.Now += TimeSpan.FromSeconds(299);
        game.Game.Directory.StepFixedTick();
        game.Game.Directory.TryEnterWorld(7_000UL, record).Status.Should().Be(OpStatus.Ok);

        game.Members(7_000UL).Should().Equal("An", "Binh", "Chi");
        game.Sink.Statuses[party[0]].Members.Select(static m => m.IsOnline).Should().Equal(true, true, true);
        game.Parties.Roster.Count.Should().Be(1);
    }

    [Fact]
    public async Task StaleDisconnect_AfterANewerConnectionTookTheSeat_LeavesItOnline()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh");
        game.Parties.Presence.OnPlayerEntered(7_000UL, game.Game.CharacterId(party[1]), "Binh", 7_000UL);

        game.Parties.Presence.OnPlayerLeft(party[1]);

        game.Sink.Statuses[party[0]].Members.Select(static m => m.IsOnline).Should().Equal(true, true);
    }

    [Fact]
    public async Task Reconnect_AfterFiveMinutes_FindsTheSeatGone()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh", "Chi");
        CharacterRecord record = await game.DisconnectAsync(party[1]);

        game.Game.Time.Now += TimeSpan.FromSeconds(300);
        for (int i = 0; i < GuildWarFixture.TickRate; i++)
        {
            game.Game.Directory.StepFixedTick();
        }

        game.Members(party[0]).Should().Equal("An", "Chi");
        game.Game.Directory.TryEnterWorld(7_000UL, record).Status.Should().Be(OpStatus.Ok);
        game.Members(7_000UL).Should().BeEmpty();
    }

    [Fact]
    public async Task Vitals_GoToMembersOnly_AtMostTwiceASecond_AndOnlyWhenChanged()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh");
        ulong outsider = await game.EnterAsync("Chi");
        game.Sink.Vitals.Clear();

        for (int i = 0; i < 2 * GuildWarFixture.TickRate; i++)
        {
            game.Game.SetHealth(party[1], 10f + i);
            game.Game.Directory.StepFixedTick();
        }

        game.Sink.Vitals.Count(v => v.Slot == 1).Should().BeInRange(1, 4);
        game.Sink.Vitals.Should().OnlyContain(v => v.Recipients.SequenceEqual(party) && !v.Recipients.Contains(outsider));

        for (int i = 0; i < 4 * GuildWarFixture.TickRate; i++)
        {
            game.Game.Directory.StepFixedTick();
        }

        PartyVitalsSnapshot[] sent = [.. game.Sink.Vitals.Where(v => v.Slot == 1).Select(v => v.Vitals)];
        sent.Zip(sent.Skip(1)).Should().OnlyContain(pair => pair.First != pair.Second, "vitals go out only when they changed");
    }

    private static IEnumerable<(string Name, string Reason)> Refusals(PartyFixture game, ulong connection) =>
        game.Notices.Lines
            .Where(line => line.Connection == connection && line.Kind == SystemNoticeKind.PartyRefused)
            .Select(static line => (line.Args[0], line.Args[1]));
}
