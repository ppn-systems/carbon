// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Desktop.Abstractions.Audio;

namespace Carbon.Desktop.Ui.Menu.Widgets;

/// <summary>
/// A menu button with every state of the shared visual language: normal, hover, pressed, keyboard focus (a 2 px ring
/// outside the frame), disabled and busy (a spinner). Hover and press ease in over about 120 ms and 60 ms; with no
/// frame time they snap, so tests and static captures see the end state.
/// </summary>
internal sealed class MenuButton
{
    /// <summary>Seconds a hover fade takes.</summary>
    public const float HoverSeconds = 0.12f;

    /// <summary>Seconds a press fade takes.</summary>
    public const float PressSeconds = 0.06f;

    private const float AppearRise = 10f;
    private const float SelectedBarWidth = 3f;

    private float _time;

    public MenuButton(string text, MenuButtonStyle style = MenuButtonStyle.Secondary)
    {
        this.Text = text;
        this.Style = style;
    }

    public RectangleF Bounds { get; set; }

    public string Text { get; set; }

    public MenuButtonStyle Style { get; set; }

    /// <summary>Gets or sets whether the button is the chosen one of a list: an ember bar down its left side.</summary>
    public bool IsSelected { get; set; }

    /// <summary>
    /// Gets or sets how far the button has arrived, 0 (unseen, ten units low) to 1 (in place). Only the drawing
    /// follows it; the hit rectangle stays at <see cref="Bounds"/>.
    /// </summary>
    public float Appear { get; set; } = 1f;

    public bool IsEnabled { get; set; } = true;

    /// <summary>Gets or sets whether the button's action is running (spinner, no clicks).</summary>
    public bool IsBusy { get; set; }

    public bool IsHovered { get; private set; }

    /// <summary>Gets or sets the sink told when the pointer starts hovering and when the button is clicked (ADR-057).</summary>
    public IUiSoundSink? Sounds { get; set; }

    public bool IsPressed { get; private set; }

    /// <summary>Gets or sets whether keyboard focus is on the button (drawn with the focus ring).</summary>
    public bool IsFocused { get; set; }

    /// <summary>Gets the eased hover amount, 0 (rest) to 1 (fully lit).</summary>
    public float HotAmount { get; private set; }

    /// <summary>Gets the eased press amount, 0 (up) to 1 (fully down).</summary>
    public float PressAmount { get; private set; }

    /// <summary>Gets the state the button draws this frame; busy and disabled win over pointer and focus.</summary>
    internal MenuButtonVisualState State =>
        this.IsBusy ? MenuButtonVisualState.Busy
        : !this.IsEnabled ? MenuButtonVisualState.Disabled
        : this.IsPressed ? MenuButtonVisualState.Pressed
        : this.IsHovered ? MenuButtonVisualState.Hovered
        : this.IsFocused ? MenuButtonVisualState.Focused
        : MenuButtonVisualState.Normal;

    /// <summary>
    /// Tracks the pointer; returns whether the button was clicked this frame. <paramref name="dt"/> advances the hover
    /// and press easing (0 snaps to the end state).
    /// </summary>
    public bool Update(Vector2 mousePos, bool leftDown, bool leftPressed, float dt = 0f)
    {
        _time += Math.Max(0f, dt);
        bool interactive = this.IsEnabled && !this.IsBusy;
        bool wasHovered = this.IsHovered;
        this.IsHovered = interactive && this.Bounds.Contains(mousePos);
        if (this.IsHovered && !wasHovered)
        {
            this.Sounds?.Hover();
        }

        if (this.IsHovered && leftPressed)
        {
            this.Sounds?.Click();
        }

        this.IsPressed = this.IsHovered && leftDown;
        this.HotAmount = Approach(this.HotAmount, this.IsHovered || this.IsFocused ? 1f : 0f, dt, HoverSeconds);
        this.PressAmount = Approach(this.PressAmount, this.IsPressed ? 1f : 0f, dt, PressSeconds);
        return this.IsHovered && leftPressed;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        if (this.Bounds.Width <= 0f || this.Appear <= 0f)
        {
            return;
        }

        RectangleF bounds = this.ArrivingBounds();
        bool live = this.IsEnabled && !this.IsBusy;
        float press = live ? this.PressAmount : 0f;
        if (this.Style is MenuButtonStyle.Secondary or MenuButtonStyle.Quit)
        {
            // A translucent face needs glass of its own over the living world behind the menus.
            UiButton.DrawFace(spriteBatch, skin, in bounds, MenuPalette.ButtonGlass.WithAlphaFactor(this.Appear), press, relief: 0f);
        }

        UiButton.DrawFace(spriteBatch, skin, in bounds, this.ResolveFill().WithAlphaFactor(this.Appear), press, live ? this.Appear : 0f);
        if (this.IsSelected)
        {
            skin.DrawFill(spriteBatch, new RectangleF(bounds.X, bounds.Y, SelectedBarWidth, bounds.Height), UiPalette.Ember.WithAlphaFactor(this.Appear));
        }
    }

    /// <summary>Draws the focus ring and the busy spinner (vector pass, after the skins).</summary>
    public void DrawOverlay(GeometryBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (this.Bounds.Width <= 0f || this.Appear <= 0f)
        {
            return;
        }

        RectangleF b = this.ArrivingBounds();
        if (this.IsFocused && this.IsEnabled)
        {
            DrawFocusRing(batch, in b, _time);
        }

        if (this.IsBusy)
        {
            MenuIcons.DrawSpinner(batch, new Vector2(b.X + 22f, b.Y + (b.Height * 0.5f)), 7f, _time, MenuPalette.FocusRing);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font)
    {
        ArgumentNullException.ThrowIfNull(font);
        if (this.Appear <= 0f)
        {
            return;
        }

        ColorRgba textColor = !this.IsEnabled || this.IsBusy
            ? MenuPalette.DisabledText
            : MenuPalette.Lerp(this.Style == MenuButtonStyle.Quit ? UiPalette.DangerText : UiPalette.TextPrimary, ColorRgba.White, this.HotAmount);
        RectangleF b = this.ContentBounds();
        TextMeasureOutcome measure = font.MeasureString(this.Text, TextLayoutOptions.Default, 1f);
        float tx = MathF.Floor(b.X + ((b.Width - measure.Width) * 0.5f));
        float ty = MathF.Floor(b.Y + ((b.Height - measure.Height) * 0.5f));
        spriteBatch.DrawOutlinedString(
            font, this.Text, new Vector2(tx, ty), textColor.WithAlphaFactor(this.Appear), UiPalette.TextOutline.WithAlphaFactor(this.Appear), 1, 1f);
    }

    /// <summary>Gets where an icon of the button goes: it arrives and presses with the face.</summary>
    internal RectangleF ContentBounds()
    {
        RectangleF b = this.ArrivingBounds();
        return new RectangleF(b.X, b.Y + MathF.Round(2f * this.PressAmount), b.Width, b.Height);
    }

    /// <summary>Draws the shared 2 px keyboard focus ring 3 px outside <paramref name="bounds"/>, with a slow, subtle pulse.</summary>
    public static void DrawFocusRing(GeometryBatch batch, in RectangleF bounds, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float pulse = 0.85f + (0.15f * MathF.Sin(time * 4f));
        RectangleF ring = new(bounds.X - 4f, bounds.Y - 4f, bounds.Width + 8f, bounds.Height + 8f);
        batch.DrawRectangle(in ring, MenuPalette.FocusRing.WithAlphaFactor(pulse), 2f);
    }

    /// <summary>Moves <paramref name="value"/> toward <paramref name="target"/> at a rate that covers 0→1 in <paramref name="seconds"/>.</summary>
    internal static float Approach(float value, float target, float dt, float seconds)
    {
        if (dt <= 0f)
        {
            return target;
        }

        float step = dt / seconds;
        return value < target ? MathF.Min(target, value + step) : MathF.Max(target, value - step);
    }

    private RectangleF ArrivingBounds()
    {
        RectangleF b = this.Bounds;
        return new RectangleF(b.X, b.Y + MathF.Round((1f - this.Appear) * AppearRise), b.Width, b.Height);
    }

    /// <summary>Gets the face colour of the current state, over the glass for a secondary button.</summary>
    internal ColorRgba ResolveFill()
    {
        if (!this.IsEnabled || this.IsBusy)
        {
            return MenuPalette.DisabledFill;
        }

        (ColorRgba rest, ColorRgba hot, ColorRgba down) = this.Style switch
        {
            MenuButtonStyle.Primary => (UiPalette.PrimaryFill, UiPalette.PrimaryHoverFill, UiPalette.PrimaryPressedFill),
            MenuButtonStyle.Secondary => (UiPalette.ButtonFill, UiPalette.ButtonHoverFill, UiPalette.ButtonPressedFill),
            MenuButtonStyle.Quit => (UiPalette.ButtonFill, UiPalette.DangerFill, UiPalette.DangerPressedFill),
            MenuButtonStyle.Danger => (UiPalette.DangerFill, UiPalette.DangerHoverFill, UiPalette.DangerPressedFill),
            _ => throw new InvalidOperationException($"Unknown button style {this.Style}."),
        };

        return MenuPalette.Lerp(MenuPalette.Lerp(rest, hot, this.HotAmount), down, this.PressAmount);
    }
}
