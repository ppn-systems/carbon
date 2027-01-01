// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Hud.Composition;
using Carbon.App.VectorArt;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The HUD renderer creates its GPU resources (geometry batch, fonts, UI skin) on first draw, so its UI state can be built
/// and exercised without a GL context, and disposing it before any draw frees nothing it never created.
/// </summary>
public sealed class HudOverlayRendererHeadlessTests
{
    [Fact]
    public void Constructor_WithoutGlContext_TouchesNoGpuApi()
    {
        IGraphicsDevice device = Substitute.For<IGraphicsDevice>();

        using HudOverlayRenderer hud = new(QuietWorld.Session(), device, new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>());

        device.ReceivedCalls().Should().BeEmpty("nothing is created on the GPU until the first draw");
        hud.State.Windows.HasOpen.Should().BeFalse();
    }

    [Fact]
    public void Dispose_BeforeAnyDraw_DisposesCleanlyAndOnlyOnce()
    {
        IGraphicsDevice device = Substitute.For<IGraphicsDevice>();
        using HudOverlayRenderer hud = new(QuietWorld.Session(), device, new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>());

        Action dispose = () =>
        {
            hud.Dispose();
            hud.Dispose();
        };

        dispose.Should().NotThrow();
        device.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public void Font_AfterDispose_IsNotCreated()
    {
        using HudOverlayRenderer hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>());
        hud.Dispose();

        Action font = () => _ = hud.Fonts.Ui;

        font.Should().Throw<ObjectDisposedException>("a disposed HUD must not create GPU resources");
    }
}
