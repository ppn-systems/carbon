// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Hud;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Audio;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The HUD's per-frame model step keeps the guard the combined render pass had: nothing advances (and nothing touches the
/// GPU) while the HUD is hidden, the world is not ready or the window is empty.
/// </summary>
public sealed class HudOverlayUpdateTests : IDisposable
{
    private readonly IGraphicsDevice _device = Substitute.For<IGraphicsDevice>();
    private readonly HudUiState _state = new();
    private readonly IWorldReadModel _world = Substitute.For<IWorldReadModel>();
    private readonly HudOverlayRenderer _hud;

    public HudOverlayUpdateTests()
    {
        _hud = new HudOverlayRenderer(_device, Substitute.For<IVectorArtStore>(), _state, uiSettings: new UiSettings());
        _state.FrameTime = DateTimeOffset.UnixEpoch;
        _state.ShowForgeModal = true;
    }

    public void Dispose()
    {
        _hud.Dispose();
        _device.Dispose();
    }

    [Theory]
    [InlineData(false, true, 1280, 720)]
    [InlineData(true, false, 1280, 720)]
    [InlineData(true, true, 0, 720)]
    [InlineData(true, true, 1280, 0)]
    public void Update_WhenGuarded_AdvancesNothing(bool visible, bool worldReady, int width, int height)
    {
        _state.IsVisible = visible;
        _world.IsReady.Returns(worldReady);

        _hud.Update(_world, width, height, 0.5f);

        _state.ModalTransition.IsVisible.Should().BeFalse("the open animation must not step while guarded");
        _state.DisplayedModalKind.Should().Be(HudModalKind.None);
        _state.FrameTime.Should().Be(DateTimeOffset.UnixEpoch, "the frame clock is read only on an updated frame");
        _device.ReceivedCalls().Should().BeEmpty("a guarded frame creates no GPU resources");
    }
}
