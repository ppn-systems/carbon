// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Inventory.Catalog;

/// <summary>The search field over the catalog grid; the survival page has none.</summary>
internal sealed class CatalogSearchLine(CreativeCatalogState catalog)
{
    public bool TryHit(Vector2 mouse, in PlayerModalLayout layout, out bool clearClicked)
    {
        clearClicked = false;
        if (catalog.IsSurvivalTab || !CreativeCatalogLayout.GetSearchBoxRect(in layout).Contains(mouse))
        {
            return false;
        }

        clearClicked = catalog.SearchInput.Text.Length > 0 && CreativeCatalogLayout.GetClearSearchRect(in layout).Contains(mouse);
        return true;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in PlayerModalLayout layout, Vector2? mouse)
    {
        RectangleF search = CreativeCatalogLayout.GetSearchBoxRect(in layout);
        bool hover = mouse is { } point && search.Contains(point);
        UiTextField.Draw(spriteBatch, skin, in search, catalog.SearchInput, hover, magnifier: true, clearable: true);
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, in PlayerModalLayout layout)
    {
        RectangleF search = CreativeCatalogLayout.GetSearchBoxRect(in layout);
        UiTextField.DrawText(
            spriteBatch, skin, font, in search, catalog.SearchInput, GameText.Get("creative.search_placeholder"), magnifier: true, clearable: true);
    }
}
