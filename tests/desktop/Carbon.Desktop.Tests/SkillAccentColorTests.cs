// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The colour a skill is drawn in, read from its <c>#RRGGBB</c> text.</summary>
public sealed class SkillAccentColorTests
{
    [Theory]
    [InlineData("#1A2b3C")]
    [InlineData("1a2B3c")]
    [InlineData("  #1A2B3C  ")]
    public void ResolveAccentColor_SixHexDigits_GivesTheColor(string hex) => Resolve(hex).Should().Be(new ColorRgba(0x1A, 0x2B, 0x3C, 255));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("#")]
    [InlineData("#12345")]
    [InlineData("#1234567")]
    [InlineData("##123456")]
    [InlineData("#GG0000")]
    [InlineData("#00GG00")]
    [InlineData("#0000GG")]
    public void ResolveAccentColor_Malformed_GivesTheDefaultColor(string? hex) => Resolve(hex).Should().Be(UiPalette.BorderActive);

    private static ColorRgba Resolve(string? hex) =>
        SkillGlyphRenderer.ResolveAccentColor(SkillBookCatalog.Embedded.All[0] with { AccentHex = hex! });
}
