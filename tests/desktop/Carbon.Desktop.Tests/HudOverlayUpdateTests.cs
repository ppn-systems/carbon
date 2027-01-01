// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.VectorArt;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The HUD's per-frame model step keeps the guard the combined render pass had: nothing advances (and nothing touches the
/// GPU) while the HUD is hidden, the world is not ready or the window is empty.
/// </summary>
public sealed class HudOverlayUpdateTests : IDisposable
{
    private readonly IGraphicsDevice _device = Substitute.For<IGraphicsDevice>();
    private readonly HudUiState _state = new();
    private readonly IWorldReadModel _world = QuietWorld.For<IWorldReadModel>();
    private readonly HudOverlayRenderer _hud;
    private readonly PlayerFiles _files = PlayerFiles.InMemory();

    public HudOverlayUpdateTests()
    {
        _hud = new HudOverlayRenderer(ShownWorldSession.Over(_world), _device, new HudStores(string.Empty, TestMachine.Resources, _files), Substitute.For<IVectorArtLibrary>(), _state);
        _state.FrameTime = DateTimeOffset.UnixEpoch;
        _hud.State.Windows.Open(_hud.ForgeWindow);
    }

    public void Dispose()
    {
        _hud.Dispose();
        _device.Dispose();
    }

    [Fact]
    public void Update_BindsTheMarksOfTheCharacterInTheWorld()
    {
        Guid character = Guid.NewGuid();
        CharacterMarks earlier = new();
        earlier.Bind(_files.Heroes, character);
        _ = earlier.ToggleFavorite(7);
        _world.IsReady.Returns(true);
        _world.ActiveCharacterId.Returns(character);
        _state.IsVisible = false;

        _hud.Stepper.Update(_world, 1280, 720, 0.016f);

        _hud.State.Marks.IsFavorite(7).Should().BeTrue();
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

        _hud.Stepper.Update(_world, width, height, 0.5f);

        _hud.State.Windows.Transition.IsVisible.Should().BeFalse("the open animation must not step while guarded");
        _state.Windows.Displayed.Should().BeNull();
        _state.FrameTime.Should().BeAfter(DateTimeOffset.UnixEpoch, "the ground counts by the frame clock also while the HUD is hidden");
        _device.ReceivedCalls().Should().BeEmpty("a guarded frame creates no GPU resources");
    }
}
