// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Targeting;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The target frame's first line holds a name and a title (ADR-108): the title gives way, never the name.</summary>
public sealed class PlayerTargetTitleLayoutTests
{
    [Theory]
    [InlineData("wwwwwwwwwwwwwwwwwwww")]
    [InlineData("mmmmwwwwmmmmwwwwmmmm")]
    [InlineData("bartholomewvaleeeeee")]
    [InlineData("ann")]
    public void EveryVietnameseTitle_StaysRightOfTheName_AndInsideTheCard(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        using BitmapFont font = Bake();
        float nameRight = PlayerTargetWidget.CardRect().X + 10f + font.MeasureString(name, TextLayoutOptions.Default, 0.9f).Width;
        string[] titles = [.. File.ReadAllLines(Path.Combine(GameTextTables(), "vi.ini"))
            .SkipWhile(static line => line != "[title]").Skip(1)
            .TakeWhile(static line => line.Length > 0 && line[0] != '[')
            .Select(static line => line[(line.IndexOf('=', StringComparison.Ordinal) + 1)..].Trim())];
        titles.Should().HaveCount(15);
        Span<char> scratch = stackalloc char[64];

        foreach (string title in titles)
        {
            ReadOnlySpan<char> fitted = PlayerTargetWidget.FitTitle(font, name, title, scratch, out float x);

            if (fitted.IsEmpty)
            {
                continue;
            }

            x.Should().BeGreaterThan(nameRight, $"{title} must not cover {name}");
            (x + font.MeasureString(fitted, TextLayoutOptions.Default, 0.78f).Width).Should().BeLessThanOrEqualTo(PlayerTargetWidget.CardRect().Right - 9.9f);
            if (name.Length == 3)
            {
                fitted.ToString().Should().Be(title, "a short name leaves room for the whole title");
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
