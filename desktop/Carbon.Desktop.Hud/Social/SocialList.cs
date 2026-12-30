// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Social;

/// <summary>One scrolling list of 44u rows: where its rows stand, the wheel, and its scroll bar.</summary>
internal sealed class SocialList
{
    public const float RowHeight = 44f;
    public const float Pitch = 46f;

    private const float BarGap = 4f;

    private readonly UiScrollBar _bar = new();

    public ScrollRange Range { get; } = new();

    public static RectangleF Track(in RectangleF bounds) => new(bounds.Right - UiScrollBar.Width, bounds.Y, UiScrollBar.Width, bounds.Height);

    /// <summary>The rows of <paramref name="count"/> entries in <paramref name="bounds"/>; they make room for the bar when it is needed.</summary>
    public UiRowList Rows(in RectangleF bounds, int count)
    {
        this.Range.Resize(count, UiRowList.Fitting(bounds.Height, RowHeight, Pitch));
        float width = this.Range.IsScrollable ? bounds.Width - UiScrollBar.Width - BarGap : bounds.Width;
        return new UiRowList(new RectangleF(bounds.X, bounds.Y, width, bounds.Height), RowHeight, Pitch, this.Range);
    }

    public void Reset() => _ = this.Range.MoveTo(0);

    public void Wheel(int notches) => _ = this.Range.Step(notches);

    /// <summary>Takes a press on the scroll bar; <see langword="false"/> when it was not on it.</summary>
    public bool Press(in RectangleF bounds, Vector2 mouse)
    {
        RectangleF track = Track(in bounds);
        this.Release(in track);
        return _bar.HandlePointer(in track, this.Range, mouse, pressed: true, down: true);
    }

    public void Drag(in RectangleF bounds, Vector2 mouse) =>
        _ = _bar.HandlePointer(Track(in bounds), this.Range, mouse, pressed: false, down: true);

    public void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, Vector2? mouse, bool pointerDown)
    {
        RectangleF track = Track(in bounds);
        if (!pointerDown)
        {
            this.Release(in track);
        }

        _bar.Draw(spriteBatch, skin, in track, this.Range, mouse);
    }

    private void Release(in RectangleF track) => _ = _bar.HandlePointer(in track, this.Range, default, pressed: false, down: false);
}
