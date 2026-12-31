// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Rift;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the keyboard reaches on the rift window (ADR-189).</summary>
public sealed class RiftWindowFocusTests : IDisposable
{
    private readonly IWorldSession _session = QuietWorld.For<IWorldSession>();
    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;
    private readonly RectangleF _panel = RiftWindowLayout.Panel(1280, 720);

    public RiftWindowFocusTests() =>
        _hud = new HudOverlayRenderer(_session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), _state);

    public void Dispose()
    {
        _hud.Dispose();
        _session.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    private RectangleF[] Stops(RiftView view)
    {
        _session.Rift.View.Returns(view);
        HudFocusTargets targets = new();
        _hud.RiftWindow.CollectFocus(targets, _session, 1280, 720);
        return [.. Enumerable.Range(0, targets.Count).Select(i => targets[i])];
    }

    [Fact]
    public void TheFirstPage_ReachesTheTierTheButtonAndTheCross()
    {
        RectangleF[] stops = this.Stops(new RiftView { HasProgress = true, MaxTier = 2 });

        stops.Should().Equal(
            RiftWindowLayout.TierDown(in _panel), RiftWindowLayout.TierUp(in _panel), RiftWindowLayout.Primary(in _panel), RiftWindowLayout.Close(in _panel));
    }

    [Fact]
    public void AMemberWhoDoesNotLead_DoesNotReachTheButtonThatIsOff()
    {
        _state.Party = new PartyView([new PartyMemberView("An", true), new PartyMemberView("Binh", true)], LeaderIndex: 0, SelfIndex: 1);

        this.Stops(new RiftView { HasProgress = true, MaxTier = 2 }).Should().NotContain(RiftWindowLayout.Primary(in _panel));
    }

    [Fact]
    public void AnOfferForOne_ReachesEnterAndNotNow()
    {
        RectangleF[] stops = this.Stops(new RiftView { Phase = RiftPhase.Offer, Tier = 1, MaxTier = 1, MemberCount = 1 });

        stops.Should().Equal(RiftWindowLayout.Agree(in _panel), RiftWindowLayout.Decline(in _panel), RiftWindowLayout.Close(in _panel));
    }
}
