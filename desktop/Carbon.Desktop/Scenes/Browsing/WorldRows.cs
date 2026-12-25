// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>What the world list draws in its rows, or in the empty box when there are none.</summary>
internal sealed class WorldRows(LocalWorldList worlds, MenuListView view, UiScaleState ui)
{
    private readonly LocalWorldRowPainter _painter = new(view.VisibleRows);
    private RectangleF _emptyBox;

    /// <summary>Places the box shown when there is no world.</summary>
    public void Layout(RectangleF emptyBox) => _emptyBox = emptyBox;

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (worlds.Items.Count == 0)
        {
            skin.DrawInset(spriteBatch, in _emptyBox, UiPalette.SlotFill, UiPalette.BorderSubtle);
        }

        view.DrawSkins(spriteBatch, skin, worlds.SelectedIndex);
    }

    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, bool focused, float time)
    {
        BitmapFont captionFont = ui.FontSet?.Caption ?? font;
        for (int i = view.First; i < view.End; i++)
        {
            RectangleF row = view.Row(i);
            bool selected = i == worlds.SelectedIndex;
            _painter.DrawGeometry(geometry, captionFont, i - view.First, worlds.Items[i], in row, selected, i == view.Hovered);
            view.DrawFocus(geometry, i, selected && focused, time);
        }
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (worlds.Items.Count == 0)
        {
            UiText.DrawCenteredText(spriteBatch, font, GameText.Get("singleplayer.empty"), in _emptyBox, UiPalette.TextMuted, UiPalette.TextOutline, 1f);
        }

        BitmapFont titleFont = ui.FontSet?.Ui ?? font;
        BitmapFont captionFont = ui.FontSet?.Caption ?? font;
        for (int i = view.First; i < view.End; i++)
        {
            RectangleF row = view.Row(i);
            _painter.DrawTexts(spriteBatch, titleFont, captionFont, i - view.First, worlds.Items[i], in row, i == worlds.SelectedIndex);
        }
    }
}
