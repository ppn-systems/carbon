// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Targeting;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The target frame holds a name and a title (ADR-108): both are read whole, at any name.</summary>
public sealed class PlayerTargetTitleLayoutTests
{
    private const float Top = 66f;

    [Theory]
    [InlineData("wwwwwwwwwwwwwwwwwwwwwwww")]
    [InlineData("mmmmwwwwmmmmwwwwmmmm")]
    [InlineData("bartholomewvaleeeeee")]
    [InlineData("ann")]
    public void EveryVietnameseTitle_IsWhole_ClearOfTheName_AndInsideTheCard(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        using BitmapFont font = Bake();
        RectangleF card = PlayerTargetWidget.CardRect(Top);
        TextMeasureOutcome shownName = font.MeasureString(name, TextLayoutOptions.Default, PlayerTargetWidget.FitNameScale(font, name));
        float nameRight = card.X + 10f + shownName.Width;
        nameRight.Should().BeLessThanOrEqualTo(card.Right - 9.9f, "the whole name is shown");
        string[] titles = [.. File.ReadAllLines(Path.Combine(GameTextTables(), "vi.ini"))
            .SkipWhile(static line => line != "[title]").Skip(1)
            .TakeWhile(static line => line.Length > 0 && line[0] != '[')
            .Select(static line => line[(line.IndexOf('=', StringComparison.Ordinal) + 1)..].Trim())];
        titles.Should().HaveCount(17);
        Span<char> scratch = stackalloc char[64];

        foreach (string title in titles)
        {
            ReadOnlySpan<char> fitted = PlayerTargetWidget.FitTitle(font, name, title, Top, scratch, out Vector2 at);

            fitted.ToString().Should().Be(title);
            TextMeasureOutcome size = font.MeasureString(fitted, TextLayoutOptions.Default, 0.78f);
            (at.X + size.Width).Should().BeLessThanOrEqualTo(card.Right - 9.9f);
            (at.Y + size.Height).Should().BeLessThanOrEqualTo(PlayerTargetWidget.HealthRect(Top).Y, "it stays above the health bar");
            bool beside = at.X > nameRight;
            bool below = at.Y >= card.Y + 5f + shownName.Height - 1f;
            (beside || below).Should().BeTrue($"{title} must not cover {name}");
            if (name.Length == 3)
            {
                beside.Should().BeTrue("a short name leaves room beside it");
            }
        }
    }

    private static string GameTextTables() =>
        Path.Combine(Path.GetDirectoryName(GameFontLoader.TryFindFontsDirectory()!)!, "localization");

    private static BitmapFont Bake()
    {
        LocaleInfo vi = GameText.Current.Locales.Single(static locale => locale.Code == "vi");
        return TrueTypeFontLoader.CreateFont(
            TrueTypeFontLoader.RasterizeAtScale("test", GameFontLoader.LoadFaces(vi, GameFontLoader.TryFindFontsDirectory()!), UnicodeGlyphRanges.LatinFull, 1f),
            Substitute.For<ITexture>(),
            1f);
    }
}
