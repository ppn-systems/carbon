// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Activities;
using Carbon.App.Networking.Session;
using Carbon.App.Networking.Social;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Adventures.Rifts.S2C;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.GuildWars.S2C;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Who the client takes to be down without having died: the fallen of a rift and the downed of a guild war.</summary>
public sealed class HeroDownRuleTests : IAsyncDisposable
{
    private readonly MultiplayerSession _session = new(new ServerOptions(), TestMachine.Paths(), new ManualClock());

    public ValueTask DisposeAsync() => _session.DisposeAsync();

    [Fact]
    public void AMemberWaitingOutAFallInARift_IsDown_UntilTheRunSaysOtherwise()
    {
        _session.Death.IsDown.Should().BeFalse();

        this.Rift(down: 0b10);
        _session.Death.IsDown.Should().BeTrue();
        _session.Death.View.Should().BeNull("a fall in a rift opens no death screen");

        this.Rift(down: 0b01);
        _session.Death.IsDown.Should().BeFalse("it is the other member who lies");
    }

    [Theory]
    [InlineData(WorldGeneratorKinds.Warfield, 4000U, true)]
    [InlineData(WorldGeneratorKinds.Warfield, 0U, false)]
    [InlineData(WorldGeneratorKinds.Skyhaven, 4000U, false)]
    public void AFighterWaitingToStandOnTheWarfield_IsDown(string world, uint respawnMs, bool down)
    {
        _session.ReplicatedWorld.Id = world;
        using GuildWarChangedEvent status = new() { Phase = GuildWarPhase.Fighting, SignedUp = true, RespawnMs = respawnMs };

        _session.Feature<GuildWarSession>().OnStatus(status);

        _session.Death.IsDown.Should().Be(down);
    }

    private void Rift(byte down)
    {
        using RiftChangedEvent status = new() { Phase = RiftPhase.Run, SelfIndex = 1, MemberCount = 2, DownMask = down };
        _session.Feature<RiftSession>().OnStatus(status);
    }
}
