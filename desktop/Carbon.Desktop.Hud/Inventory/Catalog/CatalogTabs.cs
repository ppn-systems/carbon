// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Hud.Inventory.Catalog;

/// <summary>The tabs on top of the catalog: the categories, all items and the survival bag (ADR-078).</summary>
internal sealed class CatalogTabs(CreativeCatalogState catalog)
{
    private const float ActiveTabLine = 3f;

    private static readonly ColorRgba s_tabRest = new(255, 255, 255, 8);
    private static readonly ColorRgba s_tabHover = new(255, 255, 255, 24);
    private static readonly ColorRgba s_tabActive = new(255, 255, 255, 36);

    public static string CategoryKey(CreativeCatalogCategory category) => category switch
    {
        CreativeCatalogCategory.BuildingAndStations => "creative.tab.building",
        CreativeCatalogCategory.WeaponsAndTools => "creative.tab.weapons",
        CreativeCatalogCategory.ArmorAndAccessories => "creative.tab.armor",
        CreativeCatalogCategory.MaterialsAndOres => "creative.tab.materials",
        CreativeCatalogCategory.FoodAndAlchemy => "creative.tab.consumables",
        CreativeCatalogCategory.TomesAndSpecial => "creative.tab.special",
        CreativeCatalogCategory.All => "creative.tab.all",
        CreativeCatalogCategory.SurvivalInventory => "creative.tab.survival",
        _ => "creative.tab.all",
    };

    public bool TryHit(Vector2 mouse, in PlayerModalLayout layout, out CreativeCatalogCategory category, out RectangleF rect)
    {
        for (int i = 0; i < CreativeCatalogLayout.TabCount; i++)
        {
            rect = this.Rect(in layout, i);
            if (rect.Contains(mouse))
            {
                category = (CreativeCatalogCategory)i;
                return true;
            }
        }

        category = CreativeCatalogCategory.All;
        rect = default;
        return false;
    }

    /// <summary>Draws the tabs behind the window's frame: every one but the active.</summary>
    public void DrawInactiveSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in PlayerModalLayout layout, Vector2? mouse)
    {
        for (int i = 0; i < CreativeCatalogLayout.TabCount; i++)
        {
            if (i == (int)catalog.ActiveCategory)
            {
                continue;
            }

            RectangleF rect = this.Rect(in layout, i);
            DrawTab(spriteBatch, skin, in rect, active: false, mouse is { } point && rect.Contains(point));
        }
    }

    public void DrawActiveSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in PlayerModalLayout layout)
    {
        RectangleF rect = this.Rect(in layout, (int)catalog.ActiveCategory);
        DrawTab(spriteBatch, skin, in rect, active: true, hovered: false);
    }

    public void DrawIcons(
        GeometryBatch batch, IWorldInventoryView inventory, IVectorArtLibrary? art, in PlayerModalLayout layout, float animTime, GraphicsQuality quality)
    {
        float size = MathF.Round(24f * layout.Scale);
        for (int i = 0; i < CreativeCatalogLayout.TabCount; i++)
        {
            RectangleF rect = this.Rect(in layout, i);
            Vector2 center = new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f) - MathF.Round(1f * layout.Scale));
            CreativeCatalogCategory category = (CreativeCatalogCategory)i;
            if (category == CreativeCatalogCategory.All)
            {
                CatalogTabIcons.DrawMagnifier(batch, center, 7f, UiPalette.TextPrimary, 2f);
                continue;
            }

            if (category == CreativeCatalogCategory.SurvivalInventory)
            {
                if (art is not null &&
                    inventory.Items.Rules.ItemCatalog.TryGetByCode("wooden_chest", out ItemCatalogEntry? chest) &&
                    chest is not null &&
                    art.TryGetItem(chest.Id, out CompiledItemVectorArt? chestArt) &&
                    chestArt is not null)
                {
                    InterfaceArt.Gear(batch, chestArt, center, size, 0, EnchantGlow.None, animTime, quality);
                }
                else
                {
                    CatalogTabIcons.DrawChest(batch, center, size);
                }

                continue;
            }

            if (art is not null)
            {
                uint itemId = CatalogTabIcons.RepresentativeItemId(inventory.Items.Rules.ItemCatalog, category);
                if (itemId != 0U && art.TryGetItem(itemId, out CompiledItemVectorArt? tabArt) && tabArt is not null)
                {
                    InterfaceArt.Gear(batch, tabArt, center, size, 0, EnchantGlow.None, animTime, quality);
                }
            }
        }
    }

    private static void DrawTab(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF tab, bool active, bool hovered)
    {
        skin.DrawFill(spriteBatch, in tab, UiPalette.GlassWindow);
        skin.DrawFill(spriteBatch, in tab, active ? s_tabActive : hovered ? s_tabHover : s_tabRest);
        if (active)
        {
            skin.DrawEdge(spriteBatch, in tab, UiSide.Top, ActiveTabLine, UiPalette.Ember);
        }
    }

    private RectangleF Rect(in PlayerModalLayout layout, int tab) =>
        CreativeCatalogLayout.GetTabRect(in layout, tab, (int)catalog.ActiveCategory == tab);
}
