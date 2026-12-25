// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The cheats question of the options page: the keyboard reaches the way out first (ADR-065).</summary>
public sealed class SettingsCheatsQuestionTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly SubstituteWorldSession _fake = new();
    private readonly HudUiState _state = new() { IsSingleplayer = true };
    private readonly HudOverlayRenderer _hud;

    public SettingsCheatsQuestionTests() =>
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state, uiSettings: new UiSettings());

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_fake).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void Tab_InTheQuestion_FocusesCancelFirst()
    {
        _hud.OpenSettings(SettingsPage.Options);
        RectangleF cheats = SettingsModalWidget.GetLocalCheatsButtonRectForTesting(Width, Height);
        _ = _hud.SettingsWindow.HandleSettingsClick(new Vector2(cheats.X + 8f, cheats.Y + 8f), Width, Height);

        _hud.Input.MoveFocus(_fake, backwards: false, Width, Height);

        _hud.Input.TryGetFocusPoint(_fake, Width, Height, out Vector2 point).Should().BeTrue();
        SettingsModalWidget.GetCheatsConfirmCancelRectForTesting(Width, Height).Contains(point).Should().BeTrue();
    }
}
