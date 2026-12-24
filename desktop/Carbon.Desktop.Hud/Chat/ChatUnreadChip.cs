// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>The one chip left of a closed chat: how many lines are unread and the key that opens it.</summary>
internal sealed class ChatUnreadChip
{
    private const float TextPad = 8f;

    private readonly ChatPanelState _state;

    internal ChatUnreadChip(ChatPanelState state) => _state = state;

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

    /// <summary>Draws the plate, when anything is unread.</summary>
    internal void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, in RectangleF panel)
    {
        Span<char> label = stackalloc char[32];
        int length = this.Format(label);
        if (length > 0)
        {
            HudPlate.Draw(spriteBatch, skin, ChatPanelLayout.GetChipRect(in panel, this.Width(font, label[..length])));
        }
    }

    /// <summary>Draws the count and the key.</summary>
    internal void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF panel)
    {
        Span<char> label = stackalloc char[32];
        int length = this.Format(label);
        if (length == 0)
        {
            return;
        }

        RectangleF chip = ChatPanelLayout.GetChipRect(in panel, this.Width(font, label[..length]));
        float y = chip.Y + MathF.Floor((chip.Height - (font.LineHeight * UiMetrics.CaptionScale)) * 0.5f);
        spriteBatch.DrawOutlinedString(font, label[..length], new Vector2(chip.X + TextPad, y), UiPalette.TextPrimary, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);
    }

    /// <summary>Writes "3 [Enter]", nothing when nothing is unread.</summary>
    internal int Format(Span<char> label)
    {
        int unread = this.Unread;
        if (unread <= 0)
        {
            return 0;
        }

        string key = GameText.Get("settings.key.confirm"); // Enter opens the chat; it cannot be rebound
        return label.TryWrite(CultureInfo.InvariantCulture, $"{unread} [{key}]", out int written) ? written : 0;
    }

    private float Width(BitmapFont font, ReadOnlySpan<char> label) =>
        MathF.Ceiling(font.MeasureString(label, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width) + (TextPad * 2f);
}
