// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Desktop.Hud.Settings;

namespace Carbon.Desktop.Hud.Onboarding;

/// <summary>
/// The first-session coach-mark above the vitals: one hint line with Got it and Hide tips buttons. Hint texts name keys
/// through placeholders filled from <see cref="ControlBindings"/> (<c>{move}</c>, <c>{sprint}</c>, <c>{jump}</c>,
/// <c>{attack}</c>, <c>{interact}</c>, <c>{inventory}</c>, <c>{craft}</c>, <c>{build}</c>, <c>{menu}</c>), so a hint
/// never disagrees with the Controls page.
/// </summary>
internal sealed class OnboardingHintWidget
{
    private const float Height = 40f;
    private const float PadX = 14f;
    private const float ButtonGap = 8f;
    private const float ButtonPadX = 12f;
    private const float ButtonHeight = 28f;
    private const float AboveVitals = 34f;

    private readonly CachedText _text = new();

    /// <summary>Where the parts of the coach-mark are on the canvas.</summary>
    /// <param name="Box">The whole panel.</param>
    /// <param name="GotIt">The Got it button.</param>
    /// <param name="HideAll">The Hide tips button.</param>
    internal readonly record struct Rects(RectangleF Box, RectangleF GotIt, RectangleF HideAll);

    /// <summary>Gets the hint line of <paramref name="hint"/> with its key placeholders filled (cached).</summary>
    public string TextFor(OnboardingHint hint)
    {
        ArgumentNullException.ThrowIfNull(hint);
        return _text.Format(
            hint.TextKey,
            new TextArg("move", GameText.Get(ControlBindings.Move.KeyLabel)),
            new TextArg("sprint", GameText.Get(ControlBindings.Sprint.KeyLabel)),
            new TextArg("jump", GameText.Get(ControlBindings.Jump.KeyLabel)),
            new TextArg("attack", GameText.Get(ControlBindings.Attack.KeyLabel)),
            new TextArg("interact", GameText.Get(ControlBindings.Interact.KeyLabel)),
            new TextArg("inventory", GameText.Get(ControlBindings.Inventory.KeyLabel)),
            new TextArg("craft", GameText.Get(ControlBindings.Craft.KeyLabel)),
            new TextArg("build", GameText.Get(ControlBindings.Build.KeyLabel)),
            new TextArg("menu", GameText.Get(ControlBindings.Menu.KeyLabel)));
    }

    /// <summary>Lays the coach-mark out for <paramref name="text"/>, centred above the vitals.</summary>
    internal static Rects Layout(BitmapFont font, string text, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(font);
        float textW = font.MeasureString(text, TextLayoutOptions.Default, 1f).Width;
        float gotW = font.MeasureString(GameText.Get("onboarding.got_it"), TextLayoutOptions.Default, 0.9f).Width + (ButtonPadX * 2f);
        float hideW = font.MeasureString(GameText.Get("onboarding.hide_all"), TextLayoutOptions.Default, 0.9f).Width + (ButtonPadX * 2f);
        float width = MathF.Min(textW + gotW + hideW + (PadX * 2f) + (ButtonGap * 2f), viewportWidth - 24f);
        float x = MathF.Floor((viewportWidth - width) * 0.5f);
        float y = MathF.Floor(HudLayout.GetVitalsTop(viewportHeight) - AboveVitals - Height);
        RectangleF box = new(x, y, width, Height);
        float by = y + MathF.Floor((Height - ButtonHeight) * 0.5f);
        RectangleF hide = new(box.Right - PadX + 6f - hideW, by, hideW, ButtonHeight);
        RectangleF got = new(hide.X - ButtonGap - gotW, by, gotW, ButtonHeight);
        return new Rects(box, got, hide);
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, OnboardingHint hint, int viewportWidth, int viewportHeight, Vector2? mouse)
    {
        ArgumentNullException.ThrowIfNull(skin);
        Rects r = Layout(font, this.TextFor(hint), viewportWidth, viewportHeight);
        skin.DrawInset(spriteBatch, r.Box, UiPalette.WindowFill, UiPalette.BorderActive);
        bool hoverGot = mouse is Vector2 m && r.GotIt.Contains(in m);
        bool hoverHide = mouse is Vector2 m2 && r.HideAll.Contains(in m2);
        skin.DrawButton(spriteBatch, r.GotIt, hoverGot ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill, UiPalette.ConfirmBorder);
        skin.DrawButton(spriteBatch, r.HideAll, hoverHide ? UiPalette.SlotHoverFill : UiPalette.CardFill, UiPalette.BorderSubtle);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, OnboardingHint hint, int viewportWidth, int viewportHeight)
    {
        string text = this.TextFor(hint);
        Rects r = Layout(font, text, viewportWidth, viewportHeight);
        ColorRgba outline = UiPalette.TextOutline;
        RectangleF textBox = new(r.Box.X + PadX, r.Box.Y, r.GotIt.X - ButtonGap - r.Box.X - PadX, r.Box.Height);
        float textH = font.MeasureString(text, TextLayoutOptions.Default, 1f).Height;
        spriteBatch.DrawOutlinedString(
            font,
            NineSliceUiSkin.TruncateToWidth(font, text, textBox.Width, 1f),
            new Vector2(textBox.X, textBox.Y + MathF.Floor((Height - textH) * 0.5f)),
            UiPalette.TextPrimary,
            outline,
            1,
            1f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("onboarding.got_it"), r.GotIt, UiPalette.TextPrimary, outline, 0.9f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("onboarding.hide_all"), r.HideAll, UiPalette.TextMuted, outline, 0.9f);
    }
}
