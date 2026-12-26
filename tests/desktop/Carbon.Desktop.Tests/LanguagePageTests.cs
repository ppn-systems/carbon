// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The keys of the language page: those of the other lists of the menu.</summary>
[Collection("GameText")]
public sealed class LanguagePageTests : IDisposable
{
    public void Dispose() => _ = GameText.Initialize("en");

    [Fact]
    public void Space_presses_Done_on_the_language_page()
    {
        _ = GameText.Initialize("en");
        using MenuRecordStage stage = new(1280, 720, 1, 1);
        MenuScene screen = stage.Language();

        stage.Send(screen, "Tab");
        stage.Send(screen, "Tab");
        stage.Send(screen, "Space");

        stage.Place(screen).Should().Contain("scene=Start");
    }

    [Fact]
    public void Enter_takes_the_language_that_is_marked()
    {
        _ = GameText.Initialize("en");
        using MenuRecordStage stage = new(1280, 720, 1, 1);
        MenuScene screen = stage.Language();

        stage.Send(screen, "click:640,73");
        stage.Send(screen, "type:i");
        stage.Send(screen, "Down");
        stage.Send(screen, "Enter");

        stage.Place(screen).Should().Contain("focus=list:vi").And.Contain("saved='vi'");
    }

    [Theory]
    [InlineData("Up")]
    [InlineData("Down")]
    public void An_arrow_goes_to_the_list_when_the_search_leaves_one_language(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        _ = GameText.Initialize("en");
        using MenuRecordStage stage = new(1280, 720, 1, 1);
        MenuScene screen = stage.Language();

        stage.Send(screen, "click:640,73");
        stage.Send(screen, "type:English");
        stage.Send(screen, key);

        stage.Place(screen).Should().Contain("listed=[en]").And.Contain("focus=list:en");
    }
}
