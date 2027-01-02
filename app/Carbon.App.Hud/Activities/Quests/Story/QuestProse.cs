// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Activities.Quests.Story;

/// <summary>
/// A block of words that wraps to its width and scrolls when it is longer than its space. The lines are cut when the words
/// change, so a frame only draws the ones that show.
/// </summary>
internal sealed class QuestProse
{
    private const float BarGap = 4f;

    private readonly List<Line> _lines = new(32);
    private QuestProseKey _key;
    private bool _laid;

    public ScrollRange Range { get; } = new();

    public UiScrollBar ScrollBar { get; } = new();

    /// <summary>Gets the width the words of <paramref name="body"/> wrap to; the scroll bar has its own room.</summary>
    public static float TextWidth(in RectangleF body) => body.Width - UiScrollBar.Width - BarGap;

    /// <summary>Gets the track of the scroll bar of <paramref name="body"/>.</summary>
    public static RectangleF Track(in RectangleF body) => new(body.Right - UiScrollBar.Width, body.Y, UiScrollBar.Width, body.Height);

    /// <summary>Gets whether the block is laid out from something else than <paramref name="key"/>; if so it is emptied.</summary>
    public bool Begin(in QuestProseKey key)
    {
        if (_laid && _key == key)
        {
            return false;
        }

        _key = key;
        _laid = true;
        _lines.Clear();
        _ = this.Range.MoveTo(0);
        return true;
    }

    /// <summary>Adds a paragraph, a blank line after the one before it.</summary>
    public void Add(string text, ColorRgba color)
    {
        ArgumentNullException.ThrowIfNull(text);
        BitmapFont font = _key.Font;
        if (_lines.Count > 0)
        {
            // A whole line, so that every row has one height and the scroll reaches the last.
            _lines.Add(new Line(string.Empty, 0, 0, color));
        }

        int start = 0;
        while (start < text.Length)
        {
            int end = start;
            int next = start;
            while (next < text.Length)
            {
                int space = text.IndexOf(' ', next);
                int stop = space < 0 ? text.Length : space;
                if (end > start && font.MeasureString(text.AsSpan(start, stop - start), TextLayoutOptions.Default, UiMetrics.BodyScale).Width > _key.Width)
                {
                    break;
                }

                end = stop;
                next = stop + 1;
            }

            _lines.Add(new Line(text, start, end - start, color));
            start = end + 1;
        }
    }

    /// <summary>Fits the scroll range to the space; call before drawing.</summary>
    public void Fit(in RectangleF body) => this.Range.Resize(_lines.Count, Math.Max(1, (int)(body.Height / LineStep(_key.Font))));

    /// <summary>Shows the next screenful, and the first again past the end.</summary>
    public void Page()
    {
        if (!this.Range.Step(Math.Max(1, this.Range.Visible - 1)))
        {
            _ = this.Range.MoveTo(0);
        }
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF body, Vector2? mouse, bool pointerDown)
    {
        RectangleF track = Track(in body);
        this.ScrollBar.Draw(spriteBatch, skin, in track, this.Range, mouse, pointerDown);
    }

    public void DrawText(SpriteBatch spriteBatch, in RectangleF body)
    {
        if (!_laid)
        {
            return;
        }

        float step = LineStep(_key.Font);
        float y = body.Y;
        int last = Math.Min(_lines.Count, this.Range.First + this.Range.Visible);
        for (int i = this.Range.First; i < last; i++)
        {
            Line line = _lines[i];
            spriteBatch.DrawOutlinedString(
                _key.Font, line.Source.AsSpan(line.Start, line.Length), new Vector2(body.X, y), line.Color, UiPalette.TextOutline, UiMetrics.BodyScale);
            y += step;
        }
    }

    private static float LineStep(BitmapFont font) => MathF.Max(1f, MathF.Round(font.LineHeight * UiMetrics.BodyScale));

    private readonly record struct Line(string Source, int Start, int Length, ColorRgba Color);
}
