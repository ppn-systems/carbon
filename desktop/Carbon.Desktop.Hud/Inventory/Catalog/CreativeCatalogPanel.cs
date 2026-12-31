// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Inventory.Catalog;

/// <summary>
/// The Minecraft-style creative catalog (ADR-078): its tabs, search field, <c>9x5</c> grid over the hotbar and Destroy-Item
/// slot, in the order each pass draws them.
/// </summary>
internal sealed class CreativeCatalogPanel(CreativeCatalogState catalog)
{
    /// <summary>Gets the tabs on top.</summary>
    public CatalogTabs Tabs { get; } = new(catalog);

    /// <summary>Gets the search field.</summary>
    public CatalogSearchLine SearchLine { get; } = new(catalog);

    /// <summary>Gets the grid of items.</summary>
    public CatalogGrid Grid { get; } = new(catalog);

    /// <summary>Draws what goes over the window's frame; <see cref="CatalogTabs.DrawInactiveSkin"/> goes under it.</summary>
    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldInventoryView inventory, in PlayerModalLayout layout, Vector2? mouse)
    {
        this.Tabs.DrawActiveSkin(spriteBatch, skin, in layout);
        CatalogDestroySlot.DrawSkin(spriteBatch, skin, in layout, mouse);
        if (catalog.IsSurvivalTab)
        {
            return;
        }

        this.SearchLine.DrawSkin(spriteBatch, skin, in layout, mouse);
        this.Grid.DrawSkin(spriteBatch, skin, inventory, in layout, mouse);
    }

    public void DrawGeometry(
        GeometryBatch batch, IWorldInventoryView inventory, IVectorArtLibrary? art, in PlayerModalLayout layout, float animTime, GraphicsQuality quality)
    {
        this.Tabs.DrawIcons(batch, inventory, art, in layout, animTime, quality);
        CatalogDestroySlot.DrawCross(batch, in layout);
        if (!catalog.IsSurvivalTab)
        {
            this.Grid.DrawIcons(batch, inventory, art, in layout, animTime, quality);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in PlayerModalLayout layout)
    {
        if (catalog.IsSurvivalTab)
        {
            return;
        }

        this.SearchLine.DrawText(spriteBatch, skin, fonts.Ui, in layout);
        CatalogGrid.DrawHint(spriteBatch, fonts.Caption, in layout);
    }
}
