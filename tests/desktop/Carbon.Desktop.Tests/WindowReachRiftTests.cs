// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Hud;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The rift window opens by itself only for an offer or a result that arrives while the world is shown (ADR-106).</summary>
public sealed class WindowReachRiftTests
{
    private readonly IWorldSession _session = QuietWorld.For<IWorldSession>();
    private readonly HudUiState _hud = new();

    [Fact]
    public void EnteringAWorldAgain_AfterEarlierPrompts_OpensNothing()
    {
        _session.Rift.View.Returns(new RiftView { Prompt = 3U });
        WindowReach reach = new(_session, _hud, new DesktopOptions());

        reach.Update();

        _hud.ShowRiftModal.Should().BeFalse();
    }

    [Fact]
    public void APromptThatArrivesWhileTheWorldIsShown_OpensTheWindow()
    {
        _session.Rift.View.Returns(new RiftView { Prompt = 3U });
        WindowReach reach = new(_session, _hud, new DesktopOptions());
        _session.Rift.View.Returns(new RiftView { Prompt = 4U });

        reach.Update();

        _hud.ShowRiftModal.Should().BeTrue();
    }
}
