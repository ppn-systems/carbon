// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Items;
using FluentAssertions;
using Xunit;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>A party journey takes those who are there.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class WorldJourneyPartyTests
{
    [Fact]
    public async Task RiftJourney_WithOneMemberOffline_TakesTheOthers()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("Ash", "Birch", "Cedar");
        _ = await f.DisconnectAsync(party[2]);

        (await f.SendAsync(party[0], RiftAction.Open, 1)).Error.Should().Be(RiftError.None);
        (await f.SendAsync(party[1], RiftAction.Agree)).Error.Should().Be(RiftError.None);
        f.Step(3);

        f.WorldOf(party[0]).Should().BeSameAs(f.Rift);
        f.WorldOf(party[1]).Should().BeSameAs(f.Rift);
        f.Rift.Players.TryGetByConnection(party[2].Connection, out _).Should().BeFalse();
    }
}
