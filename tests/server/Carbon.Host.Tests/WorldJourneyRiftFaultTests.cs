// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Contracts.Items;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Xunit;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>A rift that cannot be started is not left hanging.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class WorldJourneyRiftFaultTests
{
    [Fact]
    public async Task RiftJourney_WhenTheRiftWorldThrows_IsLoggedAndTheOfferEndsForTheParty()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("Ash", "Birch");
        RecordingLogger log = new();
        object offers = Field(f.Directory, "_riftOffers")!;
        Set(offers, "_logger", log);
        object runs = Field(WorldProbe.Rift(f.Rift), "_riftRuns")!;

        (await f.SendAsync(party[0], RiftAction.Open, 1)).Error.Should().Be(RiftError.None);
        Set(WorldProbe.Rift(f.Rift), "_riftRuns", null); // The rift world fails to reserve a zone.
        (await f.SendAsync(party[1], RiftAction.Agree)).Error.Should().Be(RiftError.None);
        Set(WorldProbe.Rift(f.Rift), "_riftRuns", runs);

        log.Errors.Should().ContainSingle();
        f.LastStatus(party[0]).Phase.Should().Be(RiftPhase.Ended);
        f.LastStatus(party[1]).Phase.Should().Be(RiftPhase.Ended);
        (await f.SendAsync(party[0], RiftAction.Open, 1)).Error.Should().Be(RiftError.None, "the party is free to be offered again");
    }

    [Fact]
    public async Task RiftJourney_WhenTheRiftWorldThrowsForOneMember_EndsTheOfferForThatMemberOnly()
    {
        ManualClock time = new(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));
        using RiftWorldFixture f = new(riftTime: time);
        Hero[] party = f.Party("Ash", "Birch", "Cedar");

        (await f.SendAsync(party[0], RiftAction.Open, 1)).Error.Should().Be(RiftError.None);
        time.Reading = () => // Ash has arrived; Birch has left Skyhaven and is entering.
        {
            if (f.WorldOf(party[0]).WorldId == "rift" && !f.Town.TryGetSessionByConnection(party[1].Connection, out _))
            {
                time.Reading = null;
                throw new InvalidOperationException("the world cannot take anyone");
            }
        };
        (await f.SendAsync(party[1], RiftAction.Agree)).Error.Should().Be(RiftError.None);
        (await f.SendAsync(party[2], RiftAction.Agree)).Error.Should().Be(RiftError.None);
        f.Step(3);

        time.Reading.Should().BeNull("the entry of the second member threw");
        f.WorldOf(party[0]).WorldId.Should().Be("rift");
        f.WorldOf(party[1]).WorldId.Should().Be("skyhaven");
        f.LastStatus(party[1]).Phase.Should().Be(RiftPhase.Ended);
        f.Statuses(party[0]).Should().NotContain(status => status.Phase == RiftPhase.Ended);
    }

    private static object? Field(object owner, string name) =>
        owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner);

    private static void Set(object owner, string name, object? value) =>
        owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(owner, value);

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
