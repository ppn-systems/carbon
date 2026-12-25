// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>A line of outlined text that must fit a width or sit in the middle of a box, cut with <c>".."</c>.</summary>
public static class UiText
{
    private const float NarrowestCut = 8f;

    /// <summary>
    /// Draws <paramref name="text"/> centered cleanly inside <paramref name="bounds"/> with a crisp 1px dark outline.
    /// </summary>
    public static void DrawCenteredText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        in RectangleF bounds,
        ColorRgba color,
        ColorRgba outline,
        float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        if (text.IsEmpty)
        {
            return;
        }

        TextMeasureOutcome measured = font.MeasureString(text, TextLayoutOptions.Default, scale);
        spriteBatch.DrawOutlinedString(font, text, Centered(in bounds, in measured), color, outline, 1, scale);
    }

    /// <summary>
    /// Truncates <paramref name="text"/> with <c>".."</c> using <see cref="TruncateToWidth(BitmapFont, ReadOnlySpan{char}, float, Span{char}, out TextMeasureOutcome, float)"/>.
    /// </summary>
    public static string TruncateToWidth(BitmapFont font, string text, float maxWidth, float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(font);
        if (string.IsNullOrEmpty(text) || maxWidth <= NarrowestCut)
        {
            return string.Empty;
        }

        if (font.MeasureString(text, TextLayoutOptions.Default, scale).Width <= maxWidth)
        {
            return text;
        }

        using Scratch scratch = new(stackalloc char[Scratch.StackLength], text.Length + 2);
        ReadOnlySpan<char> truncated = TruncateOverflowing(font, text, maxWidth, scratch.Chars, scale, out _);
        return truncated.Length == 2 && truncated.SequenceEqual("..") ? ".." : new string(truncated);
    }

    /// <summary>
    /// Zero-allocation O(log N) binary-search truncation returning the final <paramref name="measured"/> dimensions so callers
    /// avoid re-measuring for right-aligned or centered placement.
    /// </summary>
    public static ReadOnlySpan<char> TruncateToWidth(
        BitmapFont font,
        ReadOnlySpan<char> text,
        float maxWidth,
        Span<char> scratch,
        out TextMeasureOutcome measured,
        float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(font);
        if (text.IsEmpty || maxWidth <= NarrowestCut)
        {
            measured = default;
            return ReadOnlySpan<char>.Empty;
        }

        measured = font.MeasureString(text, TextLayoutOptions.Default, scale);
        if (measured.Width <= maxWidth)
        {
            return text;
        }

        if (scratch.Length < 2)
        {
            measured = default;
            return ReadOnlySpan<char>.Empty;
        }

        return TruncateOverflowing(font, text, maxWidth, scratch, scale, out measured);
    }

    /// <summary>
    /// Draws <paramref name="text"/> clipped to <paramref name="maxWidth"/> without heap string allocations.
    /// </summary>
    public static void DrawTruncatedOutlinedString(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        Vector2 position,
        float maxWidth,
        ColorRgba color,
        ColorRgba outline,
        float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        if (text.IsEmpty || maxWidth <= NarrowestCut)
        {
            return;
        }

        using Scratch scratch = new(stackalloc char[Scratch.StackLength], text.Length + 2);
        ReadOnlySpan<char> fitted = TruncateToWidth(font, text, maxWidth, scratch.Chars, out _, scale);
        if (!fitted.IsEmpty)
        {
            spriteBatch.DrawOutlinedString(font, fitted, position, color, outline, 1, scale);
        }
    }

    /// <summary>
    /// Draws <paramref name="text"/> centered inside <paramref name="bounds"/> and clipped to <paramref name="maxWidth"/> without heap allocations or redundant measurement.
    /// </summary>
    public static void DrawCenteredTruncatedText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        in RectangleF bounds,
        float maxWidth,
        ColorRgba color,
        ColorRgba outline,
        float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        if (text.IsEmpty || maxWidth <= NarrowestCut)
        {
            return;
        }

        using Scratch scratch = new(stackalloc char[Scratch.StackLength], text.Length + 2);
        ReadOnlySpan<char> fitted = TruncateToWidth(font, text, maxWidth, scratch.Chars, out TextMeasureOutcome measured, scale);
        if (!fitted.IsEmpty)
        {
            spriteBatch.DrawOutlinedString(font, fitted, Centered(in bounds, in measured), color, outline, 1, scale);
        }
    }

    // On whole units, so glyphs stay sharp.
    private static Vector2 Centered(in RectangleF bounds, in TextMeasureOutcome measured) => new(
        MathF.Floor(bounds.X + ((bounds.Width - measured.Width) * 0.5f)),
        MathF.Floor(bounds.Y + ((bounds.Height - measured.Height) * 0.5f)));

    private static ReadOnlySpan<char> TruncateOverflowing(
        BitmapFont font,
        ReadOnlySpan<char> text,
        float maxWidth,
        Span<char> scratch,
        float scale,
        out TextMeasureOutcome measured)
    {
        int maxPrefix = Math.Min(text.Length - 1, scratch.Length - 2);
        int bestLen = 0;
        TextMeasureOutcome bestMeasure = default;
        int lo = 1;
        int hi = maxPrefix;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            int len = mid > 0 && char.IsHighSurrogate(text[mid - 1]) ? mid - 1 : mid;
            if (len <= 0)
            {
                lo = mid + 1;
                continue;
            }

            text[..len].CopyTo(scratch);
            scratch[len] = '.';
            scratch[len + 1] = '.';
            TextMeasureOutcome candidateMeasure = font.MeasureString(scratch[..(len + 2)], TextLayoutOptions.Default, scale);
            if (candidateMeasure.Width <= maxWidth)
            {
                bestLen = len;
                bestMeasure = candidateMeasure;
                lo = mid + 1;
            }
            else
            {
                hi = len - 1;
            }
        }

        if (bestLen > 0)
        {
            text[..bestLen].CopyTo(scratch);
        }

        scratch[bestLen] = '.';
        scratch[bestLen + 1] = '.';
        ReadOnlySpan<char> result = scratch[..(bestLen + 2)];
        measured = bestLen > 0 ? bestMeasure : font.MeasureString(result, TextLayoutOptions.Default, scale);
        return result;
    }

    // The buffer a cut is made in: the caller's stack for a short text, a rented array for a long one.
    private readonly ref struct Scratch
    {
        public const int StackLength = 256;

        private readonly char[]? _rented;

        public Scratch(Span<char> stack, int length)
        {
            _rented = length > stack.Length ? ArrayPool<char>.Shared.Rent(length) : null;
            this.Chars = _rented ?? stack;
        }

        public Span<char> Chars { get; }

        public void Dispose()
        {
            if (_rented is not null)
            {
                ArrayPool<char>.Shared.Return(_rented);
            }
        }
    }
}
