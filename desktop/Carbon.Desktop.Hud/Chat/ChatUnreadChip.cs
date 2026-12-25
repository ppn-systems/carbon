// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Targeting;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>
/// The one chip left of a closed chat: a speech bubble, how many lines are unread and the key that opens the chat, drawn
/// as a key cap.
/// </summary>
internal sealed class ChatUnreadChip
{
    private const float Pad = 6f;
    private const float Gap = 5f;
    private const float TailPad = 2f;
    private const float CapHeight = 18f;
    private const float CapPad = 8f;
    private const int BubbleWidth = 11;

    private readonly ChatPanelState _state;

    internal ChatUnreadChip(ChatPanelState state) => _state = state;

    // One row of the bubble per entry, the highest of its 11 bits leftmost; the holes are its three dots.
    private static ReadOnlySpan<ushort> Bubble =>
    [
        0b01111111110,
        0b11111111111,
        0b11011011011,
        0b11111111111,
        0b11111111111,
        0b01111111110,
        0b00111000000,
        0b00110000000,
        0b00100000000,
    ];

    /// <summary>Gets the unread lines of all tabs, at most 99.</summary>
    internal int Unread
    {
        get
        {
            int unread = 0;
            for (int t = 0; t < ChatTabs.Count; t++)
            {
                unread += _state.Log.Unread((ChatTab)t);
            }

            return Math.Min(unread, 99);
        }
    }

    /// <summary>
    /// Gets the key that opens the chat as it is bound now; on the Whisper tab Enter does, to answer.
    /// </summary>
    internal string KeyName => _state.ActiveTab == ChatTab.Whisper
        ? GameText.Get("settings.key.confirm")
        : GameText.CompactKeyName(GameAction.Chat);

    /// <summary>Draws the plate, the bubble and the key cap, when anything is unread.</summary>
    internal void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, in RectangleF panel)
    {
        Span<char> digits = stackalloc char[4];
        int length = this.Format(digits);
        if (length == 0)
        {
            return;
        }

        this.Layout(font, digits[..length], in panel, out RectangleF chip, out RectangleF cap);
        HudPlate.Draw(spriteBatch, skin, in chip);
        float top = chip.Y + MathF.Floor((chip.Height - Bubble.Length) * 0.5f);
        for (int row = 0; row < Bubble.Length; row++)
        {
            for (int column = 0; column < BubbleWidth; column++)
            {
                if ((Bubble[row] & (1 << (BubbleWidth - 1 - column))) != 0)
                {
                    skin.DrawFill(spriteBatch, new RectangleF(chip.X + Pad + column, top + row, 1f, 1f), UiPalette.TextWarm);
                }
            }
        }

        InteractionPromptWidget.DrawKeyCap(spriteBatch, skin, in cap);
    }

    /// <summary>Draws the count and the key's name.</summary>
    internal void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF panel)
    {
        Span<char> digits = stackalloc char[4];
        int length = this.Format(digits);
        if (length == 0)
        {
            return;
        }

        this.Layout(font, digits[..length], in panel, out RectangleF chip, out RectangleF cap);
        float y = chip.Y + MathF.Floor((chip.Height - (font.LineHeight * UiMetrics.CaptionScale)) * 0.5f);
        spriteBatch.DrawOutlinedString(font, digits[..length], new Vector2(chip.X + Pad + BubbleWidth + Gap, y), UiPalette.TextPrimary, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, this.KeyName, in cap, UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.CaptionScale);
    }

    /// <summary>Writes the unread count, nothing when nothing is unread.</summary>
    internal int Format(Span<char> digits)
    {
        int unread = this.Unread;
        return unread > 0 && unread.TryFormat(digits, out int written, provider: CultureInfo.InvariantCulture) ? written : 0;
    }

    private void Layout(BitmapFont font, ReadOnlySpan<char> digits, in RectangleF panel, out RectangleF chip, out RectangleF cap)
    {
        float count = MathF.Ceiling(font.MeasureString(digits, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width);
        float key = MathF.Ceiling(font.MeasureString(this.KeyName, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width);
        float capWidth = MathF.Max(CapHeight, key + CapPad);
        float capLeft = Pad + BubbleWidth + Gap + count + Gap;
        chip = ChatPanelLayout.GetChipRect(in panel, capLeft + capWidth + TailPad);
        cap = new RectangleF(chip.X + capLeft, chip.Y + ((chip.Height - CapHeight) * 0.5f), capWidth, CapHeight);
    }
}
