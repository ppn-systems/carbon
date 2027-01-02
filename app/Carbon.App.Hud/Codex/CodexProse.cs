// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Codex;

/// <summary>
/// The wrapped lines of a codex text, broken once and drawn from then on without allocating: paragraphs, and entries that
/// hang beside a short label.
/// </summary>
internal sealed class CodexProse
{
    public const float LineHeight = 18f;

    private readonly List<CodexProseLine> _lines = new(32);

    public int Count => _lines.Count;

    public CodexProseLine this[int index] => _lines[index];

    public void Clear() => _lines.Clear();

    /// <summary>Leaves a line empty, between one paragraph and the next.</summary>
    public void AddGap() => _lines.Add(new CodexProseLine(string.Empty, 0, 0, 0f, null));

    /// <summary>Adds a name that opens the page of an item or of a monster, on a line of its own.</summary>
    public void AddLink(string name, float indent, string? label, ushort item, ushort monster)
    {
        ArgumentNullException.ThrowIfNull(name);
        _lines.Add(new CodexProseLine(name, 0, name.Length, indent, label, item, monster));
    }

    /// <summary>Gets where line <paramref name="index"/> lies in <paramref name="box"/> when the first shown is <paramref name="first"/>.</summary>
    public bool TryGetRect(int index, in RectangleF box, int first, out RectangleF rect)
    {
        rect = new RectangleF(
            box.X + this[index].Indent - UiMetrics.Space1, box.Y + ((index - first) * LineHeight),
            box.Width - this[index].Indent + UiMetrics.Space1, LineHeight);
        return index >= first && rect.Bottom <= box.Bottom;
    }

    /// <summary>
    /// Breaks <paramref name="text"/> into lines no wider than <paramref name="width"/> units, each <paramref name="indent"/>
    /// units from the left, the first one beside <paramref name="label"/>.
    /// </summary>
    public void Add(BitmapFont font, string text, float width, float indent = 0f, string? label = null)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(text);
        bool first = true;
        int start = 0;
        while (start < text.Length)
        {
            int end = Break(font, text, start, width);
            _lines.Add(new CodexProseLine(text, start, end - start, indent, first ? label : null));
            first = false;
            start = end;
            while (start < text.Length && text[start] == ' ')
            {
                start++;
            }
        }
    }

    /// <summary>Draws the lines from <paramref name="first"/> that fit whole in <paramref name="box"/>.</summary>
    public void Draw(SpriteBatch spriteBatch, BitmapFont font, in RectangleF box, int first)
    {
        float y = box.Y;
        for (int i = first; i < _lines.Count && y + LineHeight <= box.Bottom; i++, y += LineHeight)
        {
            CodexProseLine line = _lines[i];
            if (line.Label is { } label)
            {
                CodexText.At(spriteBatch, font, label, box.X, y, line.Indent, UiPalette.TextWarm);
            }

            CodexText.At(
                spriteBatch, font, line.Text.AsSpan(line.Start, line.Length), box.X + line.Indent, y, box.Width - line.Indent + 1f,
                line.IsLink ? UiPalette.TextWarm : line.Indent > 0f ? UiPalette.TextPrimary : UiPalette.TextMuted);
        }
    }

    private static int Break(BitmapFont font, string text, int start, float width)
    {
        int fits = start;
        for (int at = start + 1; at <= text.Length; at++)
        {
            if (at < text.Length && text[at] != ' ')
            {
                continue;
            }

            if (font.MeasureString(text.AsSpan(start, at - start), TextLayoutOptions.Default, UiMetrics.BodyScale).Width > width)
            {
                // A single word wider than the line stands alone and is cut when drawn.
                return fits > start ? fits : at;
            }

            fits = at;
        }

        return text.Length;
    }
}
