// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Settings;
using Carbon.App.VectorArt;
using Carbon.Desktop.Tests.Fakes;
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
    private readonly HudUiState _state = new() { IsOwnWorld = true };
    private readonly HudOverlayRenderer _hud;

    public SettingsCheatsQuestionTests() =>
        _hud = new HudOverlayRenderer(_fake, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), _state);

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_fake).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void Tab_InTheQuestion_FocusesCancelFirst()
    {
        _hud.OpenSettings(SettingsPage.Options);
        RectangleF cheats = SettingsRects.LocalCheats(Width, Height);
        _ = _hud.SettingsWindow.HandleSettingsClick(new Vector2(cheats.X + 8f, cheats.Y + 8f), Width, Height);

        _hud.Input.MoveFocus(_fake.Death, backwards: false, Width, Height);

        _hud.Input.TryGetFocusPoint(_fake.Death, Width, Height, out Vector2 point).Should().BeTrue();
        SettingsRects.CheatsCancel(Width, Height).Contains(point).Should().BeTrue();
    }
}
