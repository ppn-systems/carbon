// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Status.Targeting;

/// <summary>
/// Draws the hint at a bed ("[T] Lie down") in the look of the interact prompt, with the rest key as bound. Nothing is
/// allocated per frame.
/// </summary>
internal sealed class RestPromptWidget
{
    private const float Height = 24f;
    private const float Padding = 6f;
    private const float KeyCapSize = 18f;
    private const float Gap = 6f;
    private const float StackGap = 2f;

    private BitmapFont? _font;
    private RestOffer _offer;
    private int _localeVersion = -1;
    private string _label = string.Empty;
    private float _labelWidth;
    private string _keyName = string.Empty;
    private float _keyWidth;

    /// <summary>Gets the locale key of the words of <paramref name="offer"/>.</summary>
    internal static string LabelKey(RestOffer offer) => offer switch
    {
        RestOffer.LieDown => "interact.lie_down",
        RestOffer.GetUp => "interact.get_up",
        RestOffer.Taken or _ => "interact.bed_taken",
    };

    /// <summary>
    /// Gets the box of the hint by its bed, moved under <paramref name="other"/>, an interact prompt, where the two would
    /// cover each other.
    /// </summary>
    public RectangleF Layout(BitmapFont font, in RestPrompt prompt, RectangleF other)
    {
        this.Measure(font, prompt.Offer);
        float key = _keyWidth > 0f ? _keyWidth + Gap : 0f;
        RectangleF box = prompt.Stand.Place(Padding + key + _labelWidth + Padding, Height);
        return other.Width > 0f && box.Overlaps(in other)
            ? box with { Y = MathF.Ceiling(other.Y + other.Height + StackGap) }
            : box;
    }

    /// <summary>Draws the box, and the cap of the key where the key does something.</summary>
    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF box)
    {
        skin.DrawInset(spriteBatch, in box, UiPalette.WindowFill, UiPalette.BorderOuter);
        if (_keyWidth > 0f)
        {
            RectangleF cap = this.Cap(in box);
            InteractionPromptWidget.DrawKeyCap(spriteBatch, skin, in cap);
        }
    }

    /// <summary>Writes the key's name and the words.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF box)
    {
        float x = box.X + Padding;
        if (_keyWidth > 0f)
        {
            RectangleF cap = this.Cap(in box);
            UiText.DrawCenteredText(spriteBatch, font, _keyName, in cap, UiPalette.TextWarm, UiPalette.TextOutline);
            x = cap.Right + Gap;
        }

        RectangleF words = new(x, box.Y, _labelWidth, Height);
        UiText.DrawCenteredText(spriteBatch, font, _label, in words, UiPalette.TextPrimary, UiPalette.TextOutline);
    }

    private RectangleF Cap(in RectangleF box) => new(box.X + Padding, box.Y + ((Height - KeyCapSize) * 0.5f), _keyWidth, KeyCapSize);

    // Reads the words once per change.
    private void Measure(BitmapFont font, RestOffer offer)
    {
        int version = GameText.Current.Version;
        if (ReferenceEquals(_font, font) && _offer == offer && _localeVersion == version)
        {
            return;
        }

        _font = font;
        _offer = offer;
        _localeVersion = version;
        _label = GameText.Get(LabelKey(offer));
        _labelWidth = font.MeasureString(_label, TextLayoutOptions.Default, 1f).Width;
        _keyName = offer == RestOffer.Taken ? string.Empty : GameText.KeyName(GameAction.Rest);
        _keyWidth = _keyName.Length == 0 ? 0f : MathF.Max(KeyCapSize, font.MeasureString(_keyName, TextLayoutOptions.Default, 1f).Width + 8f);
    }
}
