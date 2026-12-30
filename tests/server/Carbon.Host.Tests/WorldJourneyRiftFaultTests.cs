// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.Parties.State;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Rift.Offers;
using Carbon.Application.World.Rift.Runs;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Common;
using Carbon.Items.Rift;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Xunit;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>A rift that cannot be started is not left hanging.</summary>
public sealed class WorldJourneyRiftFaultTests
{
    [Fact]
    public async Task RiftJourney_WhenTheRiftWorldThrows_IsLoggedAndTheOfferEndsForTheParty()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("Ash", "Birch");
        RecordingLogger log = new();
        RiftOffers offers = new();
        Late<PartyRoster> roster = new();
        roster.Set(f.Parties.Roster);
        Late<ISystemNoticeService> notices = new();
        notices.Set(f.Notices);
        RiftAttendance attendance = new(new Journeys(f), f.Town.Features.RiftDesk, f.Town.WorldId, roster);
        RiftTelling telling = new(f.Sink, notices, f.Rift.RiftLedger, f.Time, new WorldTicks(f.Rift.Features.Clock, RiftWorldFixture.TickRate));
        RiftSetOut setOut = new(
            offers, attendance, new FailingSeats(), new ArenaEntry(new Journeys(f), f.Rift.WorldId, WorldTransferPurpose.Rift, log), telling, log);
        long partyId = attendance.PartyOf(party[0].Record.Id)!.Value;
        RiftGroup group = RiftGroup.OfParty(partyId);
        RiftOffer offer = new(
            group, party[0].Record.Id, 1, (RiftModifier.Swift, RiftModifier.Volatile), 100UL,
            attendance.WhoCanBeAsked(party[0].Record.Id), partyId);
        offer.Agree(party[0].Record.Id, party[0].Connection);
        offer.Agree(party[1].Record.Id, party[1].Connection);
        lock (offers.Gate)
        {
            offers.AddLocked(offer);
            offers.SetOutLocked(offer);
        }

        await setOut.RunAsync(offer);

        log.Errors.Should().ContainSingle();
        f.LastStatus(party[0]).Phase.Should().Be(RiftPhase.Ended);
        f.LastStatus(party[1]).Phase.Should().Be(RiftPhase.Ended);
        lock (offers.Gate)
        {
            offers.IsTakenLocked(group, party[0].Record.Id).Should().BeFalse("the party is free to be offered again");
        }
    }

    [Fact]
    public async Task RiftJourney_WhenTheRiftWorldThrowsForOneMember_EndsTheOfferForThatMemberOnly()
    {
        ManualClock time = new(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));
        using RiftWorldFixture f = new(riftTime: time);
        Hero[] party = f.Party("Ash", "Birch", "Cedar");

        (await f.SendAsync(party[0], WorldAsks.Rift.Open, 1)).Error.Should().Be(RiftError.None);
        time.Reading = () => // Ash has arrived; Birch has left Skyhaven and is entering.
        {
            if (f.WorldOf(party[0]).WorldId == "rift" && !f.Town.TryGetSessionByConnection(party[1].Connection, out _))
            {
                time.Reading = null;
                throw new InvalidOperationException("the world cannot take anyone");
            }
        };
        (await f.SendAsync(party[1], WorldAsks.Rift.Agree)).Error.Should().Be(RiftError.None);
        (await f.SendAsync(party[2], WorldAsks.Rift.Agree)).Error.Should().Be(RiftError.None);
        f.Step(3);

        time.Reading.Should().BeNull("the entry of the second member threw");
        f.WorldOf(party[0]).WorldId.Should().Be("rift");
        f.WorldOf(party[1]).WorldId.Should().Be("skyhaven");
        f.LastStatus(party[1]).Phase.Should().Be(RiftPhase.Ended);
        f.Statuses(party[0]).Should().NotContain(status => status.Phase == RiftPhase.Ended);
    }

    // Says where everyone is; nobody travels, the zone is never reserved.
    private sealed class Journeys(RiftWorldFixture fixture) : IWorldJourneys
    {
        public string WorldIdOf(ulong connectionId) => fixture.Directory.ResolveForConnection(connectionId).WorldId;

        public ValueTask<WorldTransferOutcome> TravelAsync(WorldJourney journey, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public OpStatus CheckBalloon(ulong connectionId, string targetWorldId, int tileX, int tileY) =>
            throw new NotSupportedException();
    }

    private sealed class FailingSeats : IRiftSeats
    {
        public int TryReserveRift(
            RiftGroup group, int tier, RiftModifier first, RiftModifier second, IReadOnlyList<(Guid Id, string Name)> members,
            out Vector2[] entries) => throw new InvalidOperationException("the rift world cannot take a party");

        public void BeginRift(int zone, RiftGroup group, IReadOnlyList<Guid> arrived)
        {
        }
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<Exception?> Errors { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error)
            {
                this.Errors.Add(exception);
            }
        }
    }
}
