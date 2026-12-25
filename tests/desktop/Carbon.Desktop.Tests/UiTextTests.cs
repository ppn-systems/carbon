// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A line of text that must fit a width or sit in a box: which characters are drawn, and where.</summary>
public sealed class UiTextTests : IDisposable
{
    private static readonly BitmapFont s_font = UnevenFont.Create();
    private static readonly RectangleF s_box = new(10.3f, 20.7f, 101.5f, 33.25f);
    private static readonly ColorRgba s_color = new(1, 2, 3, 255);
    private static readonly ColorRgba s_outline = new(4, 5, 6, 255);
    private static readonly string s_long = new('m', 300);

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;

    public UiTextTests() => _sprites = new SpriteBatch(_device);

    public void Dispose()
    {
        _sprites.Dispose();
        _device.Dispose();
    }

    [Theory]
    [InlineData("", 100f, "")]
    [InlineData("Iron", 100f, "Iron")]
    [InlineData("Iron Sword of Dawn", 60f, null)]
    [InlineData("Iron", 8f, "")]
    [InlineData("long", 5000f, "long")]
    [InlineData("long", 90f, null)]
    public void TruncateToWidth_Span_CutsAndMeasuresWhatItGives(string name, float maxWidth, string? expected)
    {
        ArgumentNullException.ThrowIfNull(name);
        string text = Expand(name);
        expected = name == "long" && expected == "long" ? s_long : expected ?? Cut(text, maxWidth, 1.25f);
        Span<char> scratch = new char[400];

        ReadOnlySpan<char> fitted = NineSliceUiSkin.TruncateToWidth(s_font, text, maxWidth, scratch, out TextMeasureOutcome measured, 1.25f);

        fitted.ToString().Should().Be(expected);
        measured.Should().Be(expected.Length == 0 ? default : s_font.MeasureString(expected, TextLayoutOptions.Default, 1.25f));
        NineSliceUiSkin.TruncateToWidth(s_font, text, maxWidth, 1.25f).Should().Be(expected);
    }

    [Theory]
    [InlineData("", 100f)]
    [InlineData("Iron", 100f)]
    [InlineData("Iron Sword of Dawn", 60f)]
    [InlineData("Iron", 8f)]
    [InlineData("long", 5000f)]
    [InlineData("long", 90f)]
    public void DrawTruncatedOutlinedString_DrawsTheCutTextAtThePosition(string name, float maxWidth)
    {
        ArgumentNullException.ThrowIfNull(name);
        string text = Expand(name);
        Vector2 at = new(12.5f, 7.25f);
        byte[] expected = this.Sprites(() => this.Plain(Cut(text, maxWidth, 1.25f), at, 1.25f));

        this.Sprites(() => NineSliceUiSkin.DrawTruncatedOutlinedString(_sprites, s_font, text, at, maxWidth, s_color, s_outline, 1.25f))
            .Should().Equal(expected);
    }

    [Theory]
    [InlineData("", 100f)]
    [InlineData("Iron", 100f)]
    [InlineData("Iron Sword of Dawn", 60f)]
    [InlineData("Iron", 8f)]
    [InlineData("long", 5000f)]
    [InlineData("long", 90f)]
    public void DrawCenteredTruncatedText_CentresTheCutTextOnWholeUnits(string name, float maxWidth)
    {
        ArgumentNullException.ThrowIfNull(name);
        string text = Expand(name);
        string cut = Cut(text, maxWidth, 1.25f);
        byte[] expected = this.Sprites(() => this.Plain(cut, Centre(cut, 1.25f), 1.25f));

        this.Sprites(() => NineSliceUiSkin.DrawCenteredTruncatedText(_sprites, s_font, text, in s_box, maxWidth, s_color, s_outline, 1.25f))
            .Should().Equal(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Iron")]
    [InlineData("Iron Sword of Dawn")]
    [InlineData("long")]
    public void DrawCenteredText_CentresTheWholeTextOnWholeUnits(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        string text = Expand(name);
        byte[] expected = this.Sprites(() => this.Plain(text, Centre(text, 1.25f), 1.25f));

        this.Sprites(() => NineSliceUiSkin.DrawCenteredText(_sprites, s_font, text, in s_box, s_color, s_outline, 1.25f))
            .Should().Equal(expected);
        this.Sprites(() => NineSliceUiSkin.DrawCenteredText(_sprites, s_font, text.AsSpan(), in s_box, s_color, s_outline, 1.25f))
            .Should().Equal(expected);
    }

    private static string Expand(string name) => name == "long" ? s_long : name;

    // The longest prefix that still fits with ".." behind it, found one length at a time.
    private static string Cut(string text, float maxWidth, float scale)
    {
        if (text.Length == 0 || maxWidth <= 8f)
        {
            return string.Empty;
        }

        string candidate = text;
        for (int len = text.Length - 1; s_font.MeasureString(candidate, TextLayoutOptions.Default, scale).Width > maxWidth && len >= 0; len--)
        {
            candidate = string.Concat(text.AsSpan(0, len), "..");
        }

        return candidate;
    }

    private static Vector2 Centre(string text, float scale)
    {
        TextMeasureOutcome measured = s_font.MeasureString(text, TextLayoutOptions.Default, scale);
        return new Vector2(
            MathF.Floor(s_box.X + ((s_box.Width - measured.Width) * 0.5f)),
            MathF.Floor(s_box.Y + ((s_box.Height - measured.Height) * 0.5f)));
    }

    private void Plain(string text, Vector2 at, float scale)
    {
        if (text.Length > 0)
        {
            _sprites.DrawOutlinedString(s_font, text, at, s_color, s_outline, 1, scale);
        }
    }

    private byte[] Sprites(Action draw)
    {
        _sprites.Begin();
        draw();
        byte[] queued = BatchContents.SpriteVertexBytes(_sprites);
        _sprites.End();
        return queued;
    }
}
