// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.Parties;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Parties;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Who a party ping reaches, and which pings are dropped (ADR-122 D4).</summary>
public sealed class PartyPingTests
{
    [Fact]
    public async Task Ping_ReachesTheWholePartyInTheSendersWorld_TheSenderIncluded()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh", "Chi");

        game.Parties.Pings.Ping(party[1], 12, -7, PartyPingKind.Danger);

        game.Sink.Pings.Should().ContainSingle();
        (ulong[] recipients, string sender, int x, int y, PartyPingKind kind) = game.Sink.Pings[0];
        recipients.Should().BeEquivalentTo(party);
        (sender, x, y, kind).Should().Be(("Binh", 12, -7, PartyPingKind.Danger));
    }

    [Fact]
    public async Task Ping_SkipsAMemberInAnotherWorld()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh", "Chi");
        CharacterRecord away = await game.DisconnectAsync(party[2]);
        await game.Game.Directory.FlushDirtyPersistenceAsync();
        game.Game.Directory.TryEnterWorld(7_000UL, away with { WorldId = "overworld" }).Status.Should().Be(OpStatus.Ok);

        game.Parties.Pings.Ping(party[0], 1, 1, PartyPingKind.Go);
        game.Parties.Pings.Ping(7_000UL, 2, 2, PartyPingKind.Go);

        game.Sink.Pings[0].Recipients.Should().BeEquivalentTo([party[0], party[1]]);
        game.Sink.Pings[1].Recipients.Should().Equal(7_000UL);
    }

    [Fact]
    public async Task Ping_IsNotShownToAMemberWhoBlockedTheSender()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh", "Chi");
        game.Blocks.Blocked.Add((party[1], "An"));

        game.Parties.Pings.Ping(party[0], 1, 1, PartyPingKind.Loot);

        game.Sink.Pings.Single().Recipients.Should().BeEquivalentTo([party[0], party[2]]);
    }

    [Fact]
    public void Ping_AsksTheWorldsAndTheBlockList_WithTheGateOfThePartiesFree()
    {
        PartyParts? parties = null;
        PartyFixture.FakeNotices notices = new();
        int asked = 0;
        bool Free()
        {
            // Another thread reads who is in a party: it would wait here for as long as the ping held the gate.
            asked++;
            return Task.Run(() => parties!.Roster.TryGetPartyId(Guid.Empty, out _)).Wait(TimeSpan.FromSeconds(5));
        }

        bool free = true;
        ProbingBlocks blocks = new(() => free &= Free());
        PartyFixture.FakeSink sink = new();
        parties = new PartyParts(
            new PartyRules(), sink, notices, _ =>
            {
                free &= Free();
                return "skyhaven";
            }, blocks);
        parties.Presence.OnPlayerEntered(1UL, Guid.NewGuid(), "An", 11UL);
        parties.Presence.OnPlayerEntered(2UL, Guid.NewGuid(), "Binh", 12UL);
        parties.Service.Invite(1UL, "Binh");
        notices.Answer(2UL, accept: true);
        (asked, free) = (0, true);

        parties.Pings.Ping(1UL, 1, 1, PartyPingKind.Go);

        asked.Should().Be(4, "the sender's world, each member's and the block list of the other");
        free.Should().BeTrue();
        sink.Pings.Single().Recipients.Should().BeEquivalentTo([1UL, 2UL]);
    }

    [Fact]
    public async Task Ping_BeyondThreeInFiveSeconds_IsDroppedForThatMemberOnly()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh");
        for (int i = 0; i < 4; i++)
        {
            game.Parties.Pings.Ping(party[0], i, 0, PartyPingKind.Go);
            game.Game.Time.Now += TimeSpan.FromSeconds(1);
        }

        game.Sink.Pings.Select(p => p.TileX).Should().Equal(0, 1, 2);
        game.Parties.Pings.Ping(party[1], 9, 0, PartyPingKind.Go);
        game.Sink.Pings.Should().HaveCount(4, "the limit is per member");

        game.Game.Time.Now += TimeSpan.FromSeconds(1); // Five seconds after the first.
        game.Parties.Pings.Ping(party[0], 5, 0, PartyPingKind.Go);
        game.Parties.Pings.Ping(party[0], 6, 0, PartyPingKind.Go);

        game.Sink.Pings.Should().HaveCount(5);
        game.Sink.Pings[4].TileX.Should().Be(5);
    }

    [Theory]
    [InlineData(PartyPingKind.None, 0, 0)]
    [InlineData((PartyPingKind)4, 0, 0)]
    [InlineData(PartyPingKind.Go, SocialLimits.MaxPartyPingTile + 1, 0)]
    [InlineData(PartyPingKind.Go, 0, int.MinValue)]
    public async Task Ping_WithAnUnknownKindOrATileOutOfBounds_IsDropped(PartyPingKind kind, int x, int y)
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh");

        game.Parties.Pings.Ping(party[0], x, y, kind);

        game.Sink.Pings.Should().BeEmpty();
    }

    [Fact]
    public async Task Ping_OfAPlayerWithNoParty_IsDropped()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong alone = await game.EnterAsync("An");

        game.Parties.Pings.Ping(alone, 0, 0, PartyPingKind.Go);

        game.Sink.Pings.Should().BeEmpty();
    }

    private sealed class ProbingBlocks(Action probe) : IChatBlockList
    {
        public bool IsBlocking(ulong connectionId, string name)
        {
            probe();
            return false;
        }
    }
}
