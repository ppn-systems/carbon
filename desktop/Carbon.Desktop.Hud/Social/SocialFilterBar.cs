// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Social;

/// <summary>The head of a list of people: the name search and the All and Online chips.</summary>
internal readonly record struct SocialFilterBar(RectangleF Search, RectangleF All, RectangleF Online)
{
    private const float ChipWidth = 92f;

    public static SocialFilterBar For(in RectangleF inner)
    {
        float chipTop = inner.Y + ((UiTextField.Height - UiChip.Height) * 0.5f);
        RectangleF online = new(inner.Right - ChipWidth, chipTop, ChipWidth, UiChip.Height);
        RectangleF all = new(online.X - UiMetrics.Space1 - ChipWidth, chipTop, ChipWidth, UiChip.Height);
        return new SocialFilterBar(new RectangleF(inner.X, inner.Y, all.X - UiMetrics.Space2 - inner.X, UiTextField.Height), all, online);
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, TextFieldBuffer field, bool onlineOnly, SocialPointer pointer)
    {
        RectangleF search = this.Search;
        UiTextField.Draw(spriteBatch, skin, search, field, pointer.Over(in search), magnifier: true);
        SocialControls.Chip(spriteBatch, skin, this.All, !onlineOnly, pointer);
        SocialControls.Chip(spriteBatch, skin, this.Online, onlineOnly, pointer);
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, TextFieldBuffer field, bool onlineOnly)
    {
        UiTextField.DrawText(spriteBatch, skin, fonts.Ui, this.Search, field, GameText.Get("social.search_placeholder"), magnifier: true);
        UiChip.DrawText(spriteBatch, fonts.Ui, GameText.Get("social.filter.all"), this.All, !onlineOnly);
        UiChip.DrawText(spriteBatch, fonts.Ui, GameText.Get("social.filter.online"), this.Online, onlineOnly);
    }
}
