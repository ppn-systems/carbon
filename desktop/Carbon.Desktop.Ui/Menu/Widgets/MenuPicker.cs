// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Menu.Widgets;

/// <summary>
/// One option row of the character creator (docs/art/menu-ui.md rule 18): <c>◀ LABEL: value  n/N ▶</c>. The arrows
/// (or Left/Right while the row has focus) step through the choices, wrapping. The row only knows a count and an
/// index; the scene owns what the choices mean (traits today, races.json options later) and sets the shown value.
/// </summary>
internal sealed class MenuPicker
{
    /// <summary>The side of a swatch.</summary>
    public const float SwatchSide = 14f;

    private const float ArrowWidth = 28f;
    private const float SwatchGap = 4f;
    private const float BandHeight = 3f;

    // The room kept for "n/N", so the swatches stand still whatever the index says.
    private const float IndexRoom = 36f;

    private static readonly ColorRgba s_swatchOutline = new(0x14, 0x18, 0x24);
    private readonly MenuButton _prev = new(string.Empty, MenuButtonStyle.Secondary);
    private readonly MenuButton _next = new(string.Empty, MenuButtonStyle.Secondary);
    private float _time;

    public MenuPicker(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        this.Count = count;
    }

    /// <summary>Gets the number of choices.</summary>
    public int Count { get; private set; }

    /// <summary>Gets or sets the chosen index (clamped into range).</summary>
    public int Index
    {
        get;
        set => field = Math.Clamp(value, 0, this.Count - 1);
    }

    /// <summary>Gets or sets the row text, e.g. "HAIR: CROP" (already localized and formatted by the scene).</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Gets or sets the "n/N" text (formatted by the scene so it stays localized).</summary>
    public string IndexText { get; set; } = string.Empty;

    /// <summary>Gets or sets the whole row's rectangle.</summary>
    public RectangleF Bounds { get; set; }

    /// <summary>
    /// Gets or sets the colour of each choice, in order; <see langword="null"/> when the choices have none. With as many
    /// colours as choices, the row shows them all and a click picks one.
    /// </summary>
    public MenuSwatch[]? Swatches { get; set; }

    public bool IsFocused { get; set; }

    public bool IsEnabled { get; set; } = true;

    /// <summary>Gets the previous-choice arrow's rectangle.</summary>
    public RectangleF PrevBounds => new(this.Bounds.X, this.Bounds.Y, ArrowWidth, this.Bounds.Height);

    /// <summary>Gets the next-choice arrow's rectangle.</summary>
    public RectangleF NextBounds => new(this.Bounds.Right - ArrowWidth, this.Bounds.Y, ArrowWidth, this.Bounds.Height);

    /// <summary>Gets where the swatch of choice <paramref name="choice"/> stands; empty without swatches.</summary>
    public RectangleF SwatchBounds(int choice)
    {
        if (this.Swatches is not { } swatches || (uint)choice >= (uint)swatches.Length)
        {
            return default;
        }

        float width = (swatches.Length * (SwatchSide + SwatchGap)) - SwatchGap;
        float left = MathF.Floor(this.NextBounds.X - 8f - IndexRoom - 6f - width);
        float top = MathF.Floor(this.Bounds.Y + ((this.Bounds.Height - SwatchSide) * 0.5f));
        return new RectangleF(left + (choice * (SwatchSide + SwatchGap)), top, SwatchSide, SwatchSide);
    }

    /// <summary>Changes how many choices there are (e.g. a race with fewer options); the index is clamped.</summary>
    public void SetCount(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        this.Count = count;
        int current = this.Index;
        this.Index = current;
    }

    /// <summary>Steps by <paramref name="step"/> (±1), wrapping; returns whether the index changed.</summary>
    public bool Step(int step)
    {
        if (!this.IsEnabled || step == 0 || this.Count < 2)
        {
            return false;
        }

        this.Index = (((this.Index + step) % this.Count) + this.Count) % this.Count;
        return true;
    }

    /// <summary>
    /// Tracks the pointer; a click on an arrow steps by one, a click on a swatch goes to its choice. Returns the step
    /// taken, 0 for none.
    /// </summary>
    public int Update(Vector2 mousePos, bool leftDown, bool leftPressed, float dt)
    {
        _time += Math.Max(0f, dt);
        _prev.Bounds = this.PrevBounds;
        _next.Bounds = this.NextBounds;
        _prev.IsEnabled = this.IsEnabled;
        _next.IsEnabled = this.IsEnabled;
        if (_prev.Update(mousePos, leftDown, leftPressed, dt) && this.Step(-1))
        {
            return -1;
        }

        if (leftPressed && this.Pick(mousePos) is var picked and not 0)
        {
            return picked;
        }

        return _next.Update(mousePos, leftDown, leftPressed, dt) && this.Step(1) ? 1 : 0;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        _prev.DrawSkin(spriteBatch, skin);
        _next.DrawSkin(spriteBatch, skin);
    }

    /// <summary>Draws the arrow glyphs, the bevels and, when focused, the shared focus ring around the row.</summary>
    public void DrawOverlay(GeometryBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        _prev.DrawOverlay(batch);
        _next.DrawOverlay(batch);
        ColorRgba arrow = this.IsEnabled ? UiPalette.TextPrimary : MenuPalette.DisabledText;
        DrawArrow(batch, this.PrevBounds, left: true, arrow);
        DrawArrow(batch, this.NextBounds, left: false, arrow);
        this.DrawSwatches(batch);
        if (this.IsFocused)
        {
            MenuButton.DrawFocusRing(batch, this.Bounds, _time);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font)
    {
        ArgumentNullException.ThrowIfNull(font);
        ColorRgba black = UiPalette.TextOutline;
        float ty = MathF.Floor(this.Bounds.Y + ((this.Bounds.Height - font.LineHeight) * 0.5f));
        TextMeasureOutcome im = font.MeasureString(this.IndexText, TextLayoutOptions.Default, 1f);
        float indexX = MathF.Floor(this.NextBounds.X - 8f - im.Width);
        float textX = this.PrevBounds.Right + 8f;
        float textEnd = this.Swatches is null ? indexX : this.SwatchBounds(0).X;
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, this.Text, new Vector2(textX, ty), textEnd - textX - 8f, this.IsFocused ? UiPalette.TextWarm : UiPalette.TextPrimary, black);
        spriteBatch.DrawOutlinedString(font, this.IndexText, new Vector2(indexX, ty), UiPalette.TextMuted, black, 1f);
    }

    // Goes to the swatch under the pointer, which also takes the half of each gap beside it.
    private int Pick(Vector2 pointer)
    {
        if (!this.IsEnabled || this.Swatches is not { } swatches)
        {
            return 0;
        }

        for (int i = 0; i < swatches.Length && i < this.Count; i++)
        {
            RectangleF b = this.SwatchBounds(i);
            RectangleF hit = new(b.X - (SwatchGap * 0.5f), this.Bounds.Y, b.Width + SwatchGap, this.Bounds.Height);
            if (hit.Contains(pointer))
            {
                int step = i - this.Index;
                this.Index = i;
                return step;
            }
        }

        return 0;
    }

    private void DrawSwatches(GeometryBatch batch)
    {
        if (this.Swatches is not { } swatches)
        {
            return;
        }

        for (int i = 0; i < swatches.Length; i++)
        {
            RectangleF b = this.SwatchBounds(i);
            if (i == this.Index)
            {
                RectangleF ring = new(b.X - 3f, b.Y - 3f, b.Width + 6f, b.Height + 6f);
                batch.DrawRectangle(in ring, UiPalette.Ember, 2f);
            }

            batch.FillRectangle(new RectangleF(b.X - 1f, b.Y - 1f, b.Width + 2f, b.Height + 2f), s_swatchOutline);
            batch.FillRectangle(in b, swatches[i].Fill);
            if (swatches[i].Band is { } band)
            {
                batch.FillRectangle(new RectangleF(b.X, b.Y, b.Width, BandHeight), band);
            }
        }
    }

    private static void DrawArrow(GeometryBatch batch, in RectangleF b, bool left, ColorRgba color)
    {
        Vector2 c = new(b.X + (b.Width * 0.5f), b.Y + (b.Height * 0.5f));
        float d = left ? -1f : 1f;
        batch.FillTriangle(c + new Vector2(4f * d, 0f), c + new Vector2(-3f * d, -5f), c + new Vector2(-3f * d, 5f), color);
    }
}
