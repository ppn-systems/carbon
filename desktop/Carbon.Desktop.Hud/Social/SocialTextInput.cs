// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using Carbon.Desktop.Ui.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social;

/// <summary>
/// Single-line HUD text input supporting Vietnamese Unicode NFC normalization, grapheme-safe backspace,
/// blinking caret, and tail clipping (ADR-066).
/// </summary>
public sealed class SocialTextInput(int maxLength, bool asciiUpperOnly = false)
{
    private readonly StringBuilder _buffer = new(Math.Max(16, maxLength));
    private string _text = string.Empty;
    private float _caretTimer;

    /// <summary>Gets the maximum allowed UTF-16 character length.</summary>
    public int MaxLength { get; } = Math.Max(1, maxLength);

    /// <summary>Gets whether input is restricted to uppercase ASCII letters and digits.</summary>
    public bool AsciiUpperOnly { get; } = asciiUpperOnly;

    /// <summary>Gets or sets whether this input has keyboard focus.</summary>
    public bool IsFocused { get; set; }

    /// <summary>Gets the current cleaned text.</summary>
    public string Text => _text;

    /// <summary>Replaces the text content cleanly.</summary>
    public void SetText(string? value)
    {
        _ = _buffer.Clear();
        if (!string.IsNullOrEmpty(value))
        {
            string normalized = value.IsNormalized(NormalizationForm.FormC) ? value : value.Normalize(NormalizationForm.FormC);
            for (int i = 0; i < normalized.Length && _buffer.Length < this.MaxLength; i++)
            {
                char ch = normalized[i];
                if (this.IsAccepted(ch, out char mapped))
                {
                    _ = _buffer.Append(mapped);
                }
            }
        }

        _text = _buffer.ToString();
    }

    /// <summary>Clears the text content.</summary>
    public void Clear()
    {
        _ = _buffer.Clear();
        _text = string.Empty;
    }

    /// <summary>Advances caret blink timing while focused.</summary>
    public void Step(float dt)
    {
        if (this.IsFocused)
        {
            _caretTimer = (_caretTimer + Math.Max(0f, dt)) % 1.0f;
        }
        else
        {
            _caretTimer = 0f;
        }
    }

    /// <summary>Appends one typed character with FormC NFC composition for Vietnamese input.</summary>
    public bool AppendChar(char ch)
    {
        if (!this.IsFocused || char.IsControl(ch))
        {
            return false;
        }

        if (!this.IsAccepted(ch, out char mapped))
        {
            return false;
        }

        if (_buffer.Length >= this.MaxLength)
        {
            if (this.AsciiUpperOnly)
            {
                return false;
            }

            // Allow a combining accent at the limit only if NFC folds it back within MaxLength.
            string probe = (_text + mapped).Normalize(NormalizationForm.FormC);
            if (probe.Length > this.MaxLength)
            {
                return false;
            }

            _ = _buffer.Clear();
            _ = _buffer.Append(probe);
            _text = probe;
            _caretTimer = 0f;
            return true;
        }

        _ = _buffer.Append(mapped);
        if (!this.AsciiUpperOnly)
        {
            string raw = _buffer.ToString();
            string normalized = raw.IsNormalized(NormalizationForm.FormC) ? raw : raw.Normalize(NormalizationForm.FormC);
            if (normalized.Length > this.MaxLength)
            {
                _ = _buffer.Remove(_buffer.Length - 1, 1);
                return false;
            }

            _ = _buffer.Clear();
            _ = _buffer.Append(normalized);
            _text = normalized;
        }
        else
        {
            _text = _buffer.ToString();
        }

        _caretTimer = 0f;
        return true;
    }

    /// <summary>Removes the trailing grapheme cluster (or surrogate pair).</summary>
    public bool Backspace()
    {
        if (!this.IsFocused || _buffer.Length == 0)
        {
            return false;
        }

        string current = _buffer.ToString();
        int lastStart = 0;
        TextElementEnumerator enumerator = StringInfo.GetTextElementEnumerator(current);
        while (enumerator.MoveNext())
        {
            lastStart = enumerator.ElementIndex;
        }

        _buffer.Length = lastStart;
        _text = _buffer.ToString();
        _caretTimer = 0f;
        return true;
    }

    /// <summary>Draws the input box skin and focus highlight border.</summary>
    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, bool hovered)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ColorRgba border = this.IsFocused
            ? UiPalette.BorderActive
            : hovered ? UiPalette.BorderOuter : UiPalette.BorderSubtle;
        skin.DrawInset(spriteBatch, in bounds, UiPalette.SlotFill, border);
    }

    /// <summary>Draws the blinking caret inside geometry pass when focused.</summary>
    public void DrawCaret(GeometryBatch batch, BitmapFont font, in RectangleF bounds)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(font);
        if (!this.IsFocused || _caretTimer >= 0.52f)
        {
            return;
        }

        float textMaxW = MathF.Max(8f, bounds.Width - 18f);
        ReadOnlySpan<char> visible = SliceVisibleTail(font, _text.AsSpan(), textMaxW);
        TextMeasureOutcome m = visible.IsEmpty ? default : font.MeasureString(visible, TextLayoutOptions.Default, 1f);
        float cx = MathF.Floor(bounds.X + 8f + m.Width + 1f);
        float cy = MathF.Floor(bounds.Y + 6f);
        float ch = MathF.Max(10f, bounds.Height - 12f);
        batch.FillRectangle(new RectangleF(cx, cy, 1.5f, ch), UiPalette.BorderActive);
    }

    /// <summary>Draws either the active text (tail-clipped) or muted placeholder.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF bounds, string placeholder)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        float textMaxW = MathF.Max(8f, bounds.Width - 18f);
        float ty = MathF.Floor(bounds.Y + ((bounds.Height - font.LineHeight) * 0.5f));
        float tx = MathF.Floor(bounds.X + 8f);
        if (_text.Length == 0)
        {
            if (!string.IsNullOrEmpty(placeholder))
            {
                NineSliceUiSkin.DrawTruncatedOutlinedString(
                    spriteBatch,
                    font,
                    placeholder.AsSpan(),
                    new Vector2(tx, ty),
                    textMaxW,
                    UiPalette.TextMuted,
                    UiPalette.TextOutline,
                    1f);
            }

            return;
        }

        if (this.IsFocused)
        {
            ReadOnlySpan<char> tail = SliceVisibleTail(font, _text.AsSpan(), textMaxW);
            spriteBatch.DrawOutlinedString(font, tail, new Vector2(tx, ty), UiPalette.TextPrimary, UiPalette.TextOutline, 1, 1f);
        }
        else
        {
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                font,
                _text.AsSpan(),
                new Vector2(tx, ty),
                textMaxW,
                UiPalette.TextPrimary,
                UiPalette.TextOutline,
                1f);
        }
    }

    private static ReadOnlySpan<char> SliceVisibleTail(BitmapFont font, ReadOnlySpan<char> span, float maxWidth)
    {
        if (span.IsEmpty || font.MeasureString(span, TextLayoutOptions.Default, 1f).Width <= maxWidth)
        {
            return span;
        }

        int start = span.Length;
        while (start > 0)
        {
            int nextStart = start - 1;
            if (nextStart > 0 && char.IsLowSurrogate(span[nextStart]) && char.IsHighSurrogate(span[nextStart - 1]))
            {
                nextStart--;
            }

            if (font.MeasureString(span[nextStart..], TextLayoutOptions.Default, 1f).Width > maxWidth)
            {
                break;
            }

            start = nextStart;
        }

        return span[start..];
    }

    private bool IsAccepted(char ch, out char mapped)
    {
        if (this.AsciiUpperOnly)
        {
            if (char.IsAsciiLetter(ch))
            {
                mapped = char.ToUpperInvariant(ch);
                return true;
            }

            if (char.IsAsciiDigit(ch))
            {
                mapped = ch;
                return true;
            }

            mapped = default;
            return false;
        }

        mapped = ch;
        return !char.IsControl(ch);
    }
}
