// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;

namespace Carbon.Desktop.Hud.Economy.PlayerTrade;

/// <summary>
/// The gold steps of a trade and Clear: each step is a coin and what it adds, so that the row is not read as a count of
/// items. The numbers are written with the marks of the language.
/// </summary>
internal sealed class PlayerTradeGoldChips
{
    private const float CoinGap = 4f;

    private readonly string[] _labels = new string[PlayerTradeLayout.GoldSteps.Length];
    private int _version = -1;

    /// <summary>Gets what chip <paramref name="step"/> says: the gold it adds, such as +1,000.</summary>
    public string Label(int step)
    {
        if (_version != GameText.Current.Version)
        {
            _version = GameText.Current.Version;
            Span<char> text = stackalloc char[NumberText.MaxLength + 1];
            text[0] = '+';
            for (int i = 0; i < _labels.Length; i++)
            {
                int digits = GameText.Numbers.Quantity(PlayerTradeLayout.GoldSteps[i], text[1..]);
                _labels[i] = new string(text[..(digits + 1)]);
            }
        }

        return _labels[step];
    }

    public void DrawSkin(in HudWindowFrame f, in PlayerTradeLayout layout, PlayerTradeView trade, bool pointerDown)
    {
        float side = UiPixelGlyphs.Side(f.Skin.PixelScale);
        for (int i = 0; i < PlayerTradeLayout.GoldChipCount; i++)
        {
            RectangleF chip = layout.GoldChip(i);
            UiButtonState state = State(in f, in chip, trade, pointerDown);
            UiButton.Draw(f.SpriteBatch, f.Skin, in chip, UiButtonKind.Secondary, state);
            if (i >= _labels.Length)
            {
                continue;
            }

            RectangleF label = UiButton.LabelRect(in chip, state);
            float words = f.Font.MeasureString(this.Label(i), TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
            float left = MathF.Floor(label.X + ((label.Width - side - CoinGap - words) * 0.5f));
            UiPixelGlyphs.Draw(
                f.SpriteBatch,
                f.Skin,
                UiPixelGlyph.Coin,
                new Vector2(left + (side * 0.5f), MathF.Floor(label.Y + (label.Height * 0.5f))),
                state == UiButtonState.Disabled ? UiButton.TextColor(state) : UiPalette.GoldText);
        }
    }

    public void DrawText(in HudWindowFrame f, in PlayerTradeLayout layout, PlayerTradeView trade, bool pointerDown)
    {
        float coin = UiPixelGlyphs.Side(f.Skin.PixelScale) + CoinGap;
        for (int i = 0; i < PlayerTradeLayout.GoldChipCount; i++)
        {
            RectangleF chip = layout.GoldChip(i);
            UiButtonState state = State(in f, in chip, trade, pointerDown);
            bool step = i < _labels.Length;

            // The coin and its number are centred together: the words are written as much to the right as the coin takes.
            RectangleF words = step ? chip with { X = chip.X + MathF.Floor(coin * 0.5f) } : chip;
            UiButton.DrawLabel(f.SpriteBatch, f.Font, step ? this.Label(i) : GameText.Get("player_trade.gold_clear"), in words, state);
        }
    }

    private static UiButtonState State(in HudWindowFrame f, in RectangleF chip, PlayerTradeView trade, bool pointerDown) =>
        UiButton.Resolve(in chip, f.Mouse, pointerDown, !trade.MyLocked);
}
