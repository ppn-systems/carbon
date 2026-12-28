// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Days;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Targeting;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Sleep;

/// <summary>
/// The button that sleeps the night through, with its key, or the one line that says why not (ADR-200 D5). Nothing is
/// allocated per frame.
/// </summary>
internal sealed class NightSleepWidget
{
    private const float Padding = 14f;
    private const float KeyCapSize = 20f;
    private const float Gap = 10f;

    private BitmapFont? _font;
    private NightSleepState _state;
    private int _localeVersion = -1;
    private string _key = string.Empty;
    private string _label = string.Empty;
    private float _keyWidth = KeyCapSize;
    private float _labelWidth;

    /// <summary>Gets the line a state shows, or <see langword="null"/> when the glass shows nothing.</summary>
    internal static string? LabelKey(NightSleepState state) => state switch
    {
        NightSleepState.Offered => "sleep.button",
        NightSleepState.OthersHere => "sleep.others_here",
        NightSleepState.BloodMoon => "sleep.blood_moon",
        NightSleepState.TimeFrozen => "sleep.time_frozen",
        NightSleepState.Hunted => "sleep.hunted",
        NightSleepState.None or NightSleepState.Dozing or NightSleepState.Morning or NightSleepState.Broken or _ => null,
    };

    public void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, NightSleepState state,
        int viewportWidth, int viewportHeight, Vector2? mouse, bool pointerDown)
    {
        if (!this.Measure(font, state))
        {
            return;
        }

        RectangleF plate = this.Plate(viewportWidth, viewportHeight);
        if (state != NightSleepState.Offered)
        {
            skin.DrawInset(spriteBatch, in plate, UiPalette.WindowFill, UiPalette.BorderOuter);
            return;
        }

        UiButton.Draw(spriteBatch, skin, in plate, UiButtonKind.Primary, UiButton.Resolve(in plate, mouse, pointerDown));
        RectangleF cap = this.KeyCap(in plate);
        InteractionPromptWidget.DrawKeyCap(spriteBatch, skin, in cap);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, NightSleepState state, int viewportWidth, int viewportHeight)
    {
        if (!this.Measure(font, state))
        {
            return;
        }

        RectangleF plate = this.Plate(viewportWidth, viewportHeight);
        if (state != NightSleepState.Offered)
        {
            UiText.DrawCenteredText(spriteBatch, font, _label, in plate, UiPalette.TextWarm, UiPalette.TextOutline);
            return;
        }

        RectangleF cap = this.KeyCap(in plate);
        UiText.DrawCenteredText(spriteBatch, font, _key, in cap, UiPalette.TextWarm, UiPalette.TextOutline);
        RectangleF words = new(cap.Right + Gap, plate.Y, _labelWidth, plate.Height);
        UiText.DrawCenteredText(spriteBatch, font, _label, in words, UiPalette.TextPrimary, UiPalette.TextOutline);
    }

    private RectangleF KeyCap(in RectangleF plate) => new(
        MathF.Floor(plate.X + ((plate.Width - _keyWidth - Gap - _labelWidth) * 0.5f)),
        plate.Y + ((plate.Height - KeyCapSize) * 0.5f),
        _keyWidth,
        KeyCapSize);

    // The button keeps its width; a long reason widens its own plate.
    private RectangleF Plate(int viewportWidth, int viewportHeight)
    {
        float needed = _labelWidth + (Padding * 2f) + (_state == NightSleepState.Offered ? _keyWidth + Gap : 0f);
        return NightSleepLayout.Plate(viewportWidth, viewportHeight, MathF.Max(NightSleepLayout.Plate(viewportWidth, viewportHeight).Width, needed));
    }

    private bool Measure(BitmapFont font, NightSleepState state)
    {
        string? key = LabelKey(state);
        if (key is null)
        {
            return false;
        }

        int version = GameText.Current.Version;
        if (!ReferenceEquals(_font, font) || _state != state || _localeVersion != version)
        {
            _font = font;
            _state = state;
            _localeVersion = version;
            _label = GameText.Get(key);
            _labelWidth = font.MeasureString(_label, TextLayoutOptions.Default, 1f).Width;
            _key = GameText.KeyName(GameAction.Interact);
            _keyWidth = MathF.Max(KeyCapSize, font.MeasureString(_key, TextLayoutOptions.Default, 1f).Width + 8f);
        }

        return true;
    }
}
