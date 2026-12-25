// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes;
using Carbon.Graphics.Windowing.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The window names a hero only while that hero is in a world.</summary>
[Collection("GameText")]
public sealed class WindowTitleTests
{
    [Fact]
    public void Release_AfterAWorld_GivesTheWindowTheGamesNameAgain()
    {
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Title = "Carbon — Ann";

        new WorldSceneTelemetry().Release(window);

        window.Title.Should().Be(GameText.Get("hud.window.app_title"));
    }
}
