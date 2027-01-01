// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.VectorArt;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The rift window opens by itself only for an offer or a result that arrives while the world is shown (ADR-106).</summary>
public sealed class RiftWindowPromptTests : IDisposable
{
    private readonly IWorldSession _session = QuietWorld.For<IWorldSession>();
    private readonly HudOverlayRenderer _hud;

    public RiftWindowPromptTests() =>
        _hud = new HudOverlayRenderer(_session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), new HudUiState());

    public void Dispose()
    {
        _hud.Dispose();
        _session.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void EnteringAWorldAgain_AfterEarlierPrompts_OpensNothing()
    {
        _session.Rift.View.Returns(new RiftView { Prompt = 3U });
        _hud.RiftWindow.Sync(0f);

        _hud.RiftWindow.Sync(0f);

        _hud.RiftWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void APromptThatArrivesWhileTheWorldIsShown_OpensTheWindow()
    {
        _session.Rift.View.Returns(new RiftView { Prompt = 3U });
        _hud.RiftWindow.Sync(0f);
        _session.Rift.View.Returns(new RiftView { Prompt = 4U });

        _hud.RiftWindow.Sync(0f);

        _hud.RiftWindow.IsOpen.Should().BeTrue();
    }
}
