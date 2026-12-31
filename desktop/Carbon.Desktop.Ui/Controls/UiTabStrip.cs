// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Controls;

/// <summary>A row of tabs over a hairline, with an ember line that slides under the active one.</summary>
internal sealed class UiTabStrip
{
    public const float Height = 28f;
    public const float SlideSeconds = 0.16f;

    private const float LineHeight = 3f;

    private float _from = float.NaN;
    private float _to;
    private float _started;

    public static RectangleF TabRect(in RectangleF bounds, int index, int count)
    {
        float width = MathF.Floor(bounds.Width / Math.Max(1, count));
        return new RectangleF(bounds.X + (index * width), bounds.Y, width, bounds.Height);
    }

    public static int HitTest(in RectangleF bounds, int count, Vector2 point)
    {
        for (int i = 0; i < count; i++)
        {
            if (TabRect(in bounds, i, count).Contains(point))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Gets where the ember line starts at <paramref name="time"/>; it goes to the active tab at once with reduced motion.</summary>
    public float LineX(float target, float time, bool reduceMotion)
    {
        if (float.IsNaN(_from) || reduceMotion)
        {
            _from = target;
            _to = target;
        }
        else if (target != _to)
        {
            _from = this.At(time);
            _to = target;
            _started = time;
        }

        return this.At(time);
    }

    /// <summary>Draws the hairline and the line in a skin pass.</summary>
    public void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, int count, int active, float time, bool reduceMotion)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawEdge(spriteBatch, in bounds, UiSide.Bottom, 1f, UiPalette.Hairline);
        RectangleF tab = TabRect(in bounds, active, count);
        float x = MathF.Round(this.LineX(tab.X, time, reduceMotion));
        skin.DrawEdge(spriteBatch, new RectangleF(x, bounds.Y, tab.Width, bounds.Height), UiSide.Bottom, LineHeight, UiPalette.Ember);
    }

    /// <summary>Draws one label in a text pass.</summary>
    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, ReadOnlySpan<char> label, in RectangleF bounds, int index, int count, bool active)
    {
        RectangleF tab = TabRect(in bounds, index, count);
        UiText.DrawCenteredTruncatedText(
            spriteBatch, font, label, in tab, tab.Width - UiMetrics.Space1, active ? UiPalette.TextPrimary : UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
    }

    private float At(float time) => _from + ((_to - _from) * UiMotion.EaseOutCubic((time - _started) / SlideSeconds));
}
