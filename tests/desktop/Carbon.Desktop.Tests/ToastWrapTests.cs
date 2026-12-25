// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A notice that does not fit one line takes two, and the notices under it make room.</summary>
public sealed class ToastWrapTests
{
    [Fact]
    public void LongNotice_TakesTwoWholeLines_AndTheNextOneStandsUnderIt()
    {
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(GameText.Current.Locales[0]));
        ToastFeedWidget toasts = new();
        string said = string.Join(' ', Enumerable.Repeat("notice", 14));
        toasts.Push(said);
        toasts.Push("Saved");

        toasts.Arrange(font);

        (string first, string second) = toasts.Lines(0);
        second.Should().NotBeEmpty();
        $"{first} {second}".Should().Be(said, "nothing is cut");
        RectangleF upper = toasts.Box(0, 1000f, 100f);
        upper.Height.Should().BeGreaterThan(ToastFeedWidget.BoxHeight);
        toasts.Box(1, 1000f, 100f).Y.Should().Be(upper.Bottom + ToastFeedWidget.BoxGap);
    }

    [Fact]
    public void LongNotice_Repeated_KeepsItsCountOnTheLastLine()
    {
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(GameText.Current.Locales[0]));
        ToastFeedWidget toasts = new();
        string said = string.Join(' ', Enumerable.Repeat("notice", 14));
        toasts.Push(said);
        toasts.Push(said);

        toasts.Arrange(font);

        toasts.Lines(0).Second.Should().EndWith("notice\u00A0×2");
    }
}
