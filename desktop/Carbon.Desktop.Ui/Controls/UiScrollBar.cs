// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Ui.Controls;

/// <summary>The one scroll bar. It shows only when something is hidden; the thumb keeps the point it was grabbed at.</summary>
internal sealed class UiScrollBar
{
    public const float Width = 6f;
    public const float HitWidth = 14f;
    public const float MinThumb = 24f;

    private static readonly ColorRgba s_track = new(255, 255, 255, 14);
    private static readonly ColorRgba s_thumb = new(152, 163, 180, 120);
    private static readonly ColorRgba s_thumbHeld = new(152, 163, 180, 200);

    private float _grab;

    /// <summary>Gets whether the thumb is being dragged.</summary>
    public bool IsDragging { get; private set; }

    /// <summary>Gets the thumb inside <paramref name="track"/>.</summary>
    public static RectangleF ThumbRect(in RectangleF track, ScrollRange range)
    {
        if (!range.IsScrollable)
        {
            return default;
        }

        float length = MathF.Min(track.Height, MathF.Max(MinThumb, MathF.Round(track.Height * range.Visible / range.Total)));
        float top = track.Y + MathF.Round((track.Height - length) * range.First / range.Max);
        return new RectangleF(track.X, top, track.Width, length);
    }

    /// <summary>Gets the area that takes clicks, wider than the drawn track.</summary>
    public static RectangleF HitRect(in RectangleF track) =>
        new(track.X - ((HitWidth - track.Width) * 0.5f), track.Y, HitWidth, track.Height);

    /// <summary>Ends a drag. A new press calls this, wherever it lands: the pointer's release is not reported.</summary>
    public void Release() => this.IsDragging = false;

    /// <summary>
    /// Follows the pointer: a press on the thumb drags it, a press on the track moves one page. Returns whether the pointer
    /// belongs to the bar.
    /// </summary>
    public bool HandlePointer(in RectangleF track, ScrollRange range, Vector2 mouse, bool pressed, bool down)
    {
        if (pressed)
        {
            this.Release();
        }

        if (!range.IsScrollable || !down)
        {
            this.IsDragging = false;
            return false;
        }

        RectangleF thumb = ThumbRect(in track, range);
        if (pressed)
        {
            if (!HitRect(in track).Contains(mouse))
            {
                return false;
            }

            if (mouse.Y >= thumb.Y && mouse.Y < thumb.Bottom)
            {
                this.IsDragging = true;
                _grab = mouse.Y - thumb.Y;
            }
            else
            {
                _ = range.Step(mouse.Y < thumb.Y ? -range.Visible : range.Visible);
                return true;
            }
        }

        if (!this.IsDragging)
        {
            return false;
        }

        float travel = MathF.Max(1f, track.Height - thumb.Height);
        _ = range.MoveTo((int)MathF.Round(Math.Clamp((mouse.Y - _grab - track.Y) / travel, 0f, 1f) * range.Max));
        return true;
    }

    /// <summary>Draws the track and thumb in a skin pass.</summary>
    public void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF track, ScrollRange range, Vector2? mouse, bool pointerDown = true)
    {
        if (!range.IsScrollable)
        {
            return;
        }

        RectangleF thumb = ThumbRect(in track, range);
        bool held = (this.IsDragging && pointerDown) || (mouse is { } point && HitRect(in track).Contains(point));
        skin.DrawFill(spriteBatch, in track, s_track);
        skin.DrawFill(spriteBatch, in thumb, held ? s_thumbHeld : s_thumb);
    }
}
