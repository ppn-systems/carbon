// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Rendering.Fonts;
using Carbon.Desktop.Rendering.Hud.Character;
using Carbon.Desktop.Rendering.Hud.Inventory;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Item tooltip size and placement, pinned to the inventory's values before the shared tooltip renderer.</summary>
public sealed class ItemTooltipGeometryTests : IDisposable
{
    private static readonly List<ItemTooltipLine> s_lines =
    [
        new("Iron Sword +3", UiPalette.TextWarm, GameFontRole.Display),
        new("Melee weapon", UiPalette.TextMuted),
        new("A long description line that is wide enough to wrap inside the tooltip at its widest allowed size.", UiPalette.TextPrimary),
    ];

    private readonly GameFontSet _fonts = new(Bake());

    public void Dispose() => _fonts.Dispose();

    [Theory]
    [InlineData(1280, 720, 400f, 400f, "416,282,420,110")]
    [InlineData(1280, 720, 1270f, 10f, "848,12,420,110")]
    [InlineData(1920, 1080, 600f, 500f, "616,382,420,110")]
    public void ComputeTooltipRect_SampleLines_MatchesThePinnedGeometry(int width, int height, float mouseX, float mouseY, string expected)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(width, height);

        RectangleF tip = InventoryModalWidget.ComputeTooltipRect(s_lines, _fonts, in layout, new Vector2(mouseX, mouseY), width, height);

        $"{tip.X:0.##},{tip.Y:0.##},{tip.Width:0.##},{tip.Height:0.##}".Should().Be(expected);
    }

    private static BitmapFont Bake()
    {
        string fontsDirectory = GameFontLoader.TryFindFontsDirectory() ?? throw new InvalidOperationException("resources/fonts not found");
        LocaleInfo? en = null;
        foreach (LocaleInfo locale in GameText.Current.Locales)
        {
            if (locale.Code == "en")
            {
                en = locale;
            }
        }

        return TrueTypeFontLoader.CreateFont(TrueTypeFontLoader.RasterizeAtScale("test", GameFontLoader.LoadFaces(en!, fontsDirectory), UnicodeGlyphRanges.LatinFull, 1f), Substitute.For<ITexture>(), 1f);
    }
}
