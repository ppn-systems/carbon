// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Menu.Widgets;

/// <summary>A "Remember me" style checkbox: a square with a check, then its label (and an optional note under it).</summary>
internal sealed class MenuCheckbox
{
    private float _time;

    public MenuCheckbox(string label) => this.Label = label;

    public string Label { get; }

    /// <summary>Gets or sets a muted line under the label (e.g. what remembering stores).</summary>
    public string Note { get; set; } = string.Empty;

    public bool IsChecked { get; set; }

    public bool IsFocused { get; set; }

    /// <summary>Gets or sets whether a click changes the box.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Gets whether the pointer is over the row.</summary>
    public bool IsHovered { get; private set; }

    /// <summary>Gets or sets the clickable row (box plus label).</summary>
    public RectangleF Bounds { get; set; }

    private RectangleF Box => new(this.Bounds.X, this.Bounds.Y + MathF.Floor((this.Bounds.Height - 22f) * 0.5f), 22f, 22f);

    /// <summary>Toggles on a click inside the row; returns whether it was clicked.</summary>
    public bool Update(Vector2 mousePos, bool leftPressed, float dt = 0f)
    {
        _time += Math.Max(0f, dt);
        this.IsHovered = this.Bounds.Contains(mousePos);
        if (leftPressed && this.IsHovered && this.IsEnabled)
        {
            this.IsChecked = !this.IsChecked;
            return true;
        }

        return false;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        RectangleF box = this.Box;
        ColorRgba border = this.IsFocused || this.IsChecked ? UiPalette.BorderActive : this.IsHovered ? MenuPalette.HoverBorder : UiPalette.BorderSubtle;
        skin.DrawInset(spriteBatch, in box, this.IsFocused || this.IsHovered ? UiPalette.SlotSelectedFill : UiPalette.SlotFill, border);
    }

    public void DrawGeometry(GeometryBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        RectangleF box = this.Box;
        if (this.IsChecked)
        {
            batch.DrawLine(new Vector2(box.X + 5f, box.Y + 11f), new Vector2(box.X + 9f, box.Y + 16f), UiPalette.BorderActive, 3f);
            batch.DrawLine(new Vector2(box.X + 9f, box.Y + 16f), new Vector2(box.X + 17f, box.Y + 6f), UiPalette.BorderActive, 3f);
        }

        if (this.IsFocused)
        {
            MenuButton.DrawFocusRing(batch, in box, _time);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font)
    {
        ArgumentNullException.ThrowIfNull(font);
        RectangleF box = this.Box;
        float ty = MathF.Floor(this.Bounds.Y + ((this.Bounds.Height - font.LineHeight) * 0.5f));
        spriteBatch.DrawOutlinedString(font, this.Label, new Vector2(box.Right + 10f, ty), !this.IsEnabled ? MenuPalette.DisabledText : this.IsFocused ? UiPalette.TextWarm : UiPalette.TextPrimary, UiPalette.TextOutline, 1f);
        if (this.Note.Length > 0)
        {
            float x = box.Right + 10f;
            UiText.DrawTruncatedOutlinedString(spriteBatch, font, this.Note, new Vector2(x, ty + font.LineHeight + 1f), this.Bounds.Right - x, UiPalette.TextMuted, UiPalette.TextOutline);
        }
    }
}
