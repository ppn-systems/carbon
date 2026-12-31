// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Adventures.Towers;
using FluentAssertions;
using Xunit;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>A journey into an arena that throws after the player has arrived still counts them in.</summary>
public sealed class ArenaEntryTests
{
    [Fact]
    public async Task TowerClimber_WhoArrivedAlthoughTheJourneyThrew_GetsTheirRun()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        f.Sink.ZoneTransferSending = static _ => throw new InvalidOperationException("the move cannot be told");

        TowerStatusSnapshot reply = await f.SendAsync(hero, WorldAsks.Tower.Enter, 1);

        reply.Phase.Should().Be(TowerPhase.Fighting);
        f.WorldOf(hero).Should().BeSameAs(f.Tower);
    }

    [Fact]
    public async Task RiftMember_WhoArrivedAlthoughTheJourneyThrew_IsInTheRun_AndTheNextStillTravels()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh", "Chi");
        await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);
        await f.SendAsync(party[1], WorldAsks.Rift.Agree);
        f.Sink.ZoneTransferSending = connection =>
        {
            if (connection == party[1].Connection)
            {
                throw new InvalidOperationException("the move cannot be told");
            }
        };

        await f.SendAsync(party[2], WorldAsks.Rift.Agree);
        f.Step(3);

        party.Should().OnlyContain(hero => f.WorldOf(hero) == f.Rift);
        f.LastStatus(party[1]).Phase.Should().Be(RiftPhase.Run);
        f.LastStatus(party[1]).AwayMask.Should().Be(0);
    }
}
