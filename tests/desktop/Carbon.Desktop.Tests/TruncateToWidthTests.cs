// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Audit round 2, PERF-9: <see cref="NineSliceUiSkin.TruncateToWidth(BitmapFont, string, float, float)"/> no longer builds a string per step.</summary>
public sealed class TruncateToWidthTests
{
    private static readonly BitmapFont s_font = UnevenFont.Create();

    [Fact]
    public void TruncateToWidth_ManyTextsAndWidths_MatchesTheStringPerStepAlgorithm()
    {
        string[] texts = ["Iron Sword", "Crystal Staff of the Ancient Mage", "WWWWWWWWWWWWWW", "iiiiiiiiiiiiiiiiiiii", "AV", "A", new string('m', 300)];
        foreach (string text in texts)
        {
            for (float width = 0f; width <= 420f; width += 3.5f)
            {
                foreach (float scale in new[] { 1f, 1.25f })
                {
                    NineSliceUiSkin.TruncateToWidth(s_font, text, width, scale).Should().Be(
                        Reference(s_font, text, width, scale),
                        $"'{text}' at width {width}, scale {scale} must truncate exactly as before");
                }
            }
        }
    }

    [Fact]
    public void TruncateToWidth_OverlongLabel_AllocatesOnlyTheResult()
    {
        string text = "Crystal Staff of the Ancient Mage, Tier Five";
        _ = NineSliceUiSkin.TruncateToWidth(s_font, text, 90f);

        AllocationWindow open = AllocationProbe.Start();
        string result = NineSliceUiSkin.TruncateToWidth(s_font, text, 90f);
        AllocationResult window = open.Stop(1);

        long resultBytes = 22 + (2L * result.Length) + 8;
        window.Bytes.Should().BeLessThanOrEqualTo(resultBytes, $"only the returned string may be allocated (it was one string per step) ({window})");
    }

    // The implementation before PERF-9: one string.Concat per candidate length.
    private static string Reference(BitmapFont font, string text, float maxWidth, float scale)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 8f)
        {
            return string.Empty;
        }

        if (font.MeasureString(text, TextLayoutOptions.Default, scale).Width <= maxWidth)
        {
            return text;
        }

        const string ellipsis = "..";
        for (int len = text.Length - 1; len > 0; len--)
        {
            string candidate = string.Concat(text.AsSpan(0, len), ellipsis);
            if (font.MeasureString(candidate, TextLayoutOptions.Default, scale).Width <= maxWidth)
            {
                return candidate;
            }
        }

        return ellipsis;
    }
}
