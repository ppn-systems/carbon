// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Application.Parties;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-101: the party step of the tick allocates nothing in steady state.</summary>
public sealed class PartyAllocationTests
{
    [Fact]
    public void Pulse_FortyPartiesOfFive_AllocatesNothing()
    {
        PartyFixture.FakeNotices notices = new();
        QuietSink sink = new();
        PartyParts parties = new(new PartyRules(), sink, notices);
        for (int p = 0; p < 40; p++)
        {
            for (int i = 0; i < 5; i++)
            {
                ulong connection = (ulong)((p * 5) + i + 1);
                string name = connection.ToString(CultureInfo.InvariantCulture);
                parties.Presence.OnPlayerEntered(connection, Guid.NewGuid(), name, connection);
                if (i > 0)
                {
                    parties.Service.Command((ulong)((p * 5) + 1), Carbon.Contracts.Social.PartyAction.Invite, name);
                    notices.Answer(connection, accept: true);
                }
            }
        }

        parties.Roster.Count.Should().Be(40);
        int health = 0;
        bool Read(ulong connection, out PartyVitalsSnapshot vitals)
        {
            vitals = new PartyVitalsSnapshot(health, 100, 10, 10, 100UL, 1, 1, "skyhaven", false);
            return true;
        }

        PartyVitalsReader read = Read;

        AllocationResult window = AllocationProbe.Measure(100, warmupIterations: 100, _ =>
        {
            health++;
            parties.Heartbeat.Pulse(read);
        });

        sink.Vitals.Should().BeGreaterThan(0);
        window.Bytes.Should().Be(0, $"{window}");
    }

    [Fact]
    public async Task TickReads_OfAPartyOfFive_AllocateNothing()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh", "Chi", "Dung", "Em");
        Guid an = game.Game.CharacterId(party[0]);

        AllocationResult window = AllocationProbe.Measure(100, warmupIterations: 100, iteration =>
        {
            Span<PartyMemberRef> members = stackalloc PartyMemberRef[5];
            _ = game.Parties.Roster.CopyMembers(an, members);
            _ = game.Parties.Roster.TakeLootTurn(an);
            _ = game.Game.Directory.TryReadPartyVitals(party[4], out _);
        });

        window.Bytes.Should().Be(0, $"{window}");
    }

    private sealed class QuietSink : IPartyOutboundSink
    {
        public int Vitals { get; private set; }

        public void SendPartyPing(ReadOnlySpan<ulong> recipientConnectionIds, string senderName, int tileX, int tileY, PartyPingKind kind)
        {
        }

        public void SendPartyStatus(ulong connectionId, PartyStatusView view)
        {
        }

        public void SendPartyVitals(ReadOnlySpan<ulong> recipientConnectionIds, byte slot, in PartyVitalsSnapshot vitals) => this.Vitals++;
    }
}
