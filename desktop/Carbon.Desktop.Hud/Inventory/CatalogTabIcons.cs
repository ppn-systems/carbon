// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>What the catalog's tabs carry: the item that stands for a category, and the two shapes drawn by hand.</summary>
internal static class CatalogTabIcons
{
    private static readonly ColorRgba s_chestWood = new(156, 102, 52, 255);
    private static readonly ColorRgba s_chestLid = new(126, 80, 38, 255);
    private static readonly ColorRgba s_chestTrim = new(56, 36, 18, 255);
    private static readonly ColorRgba s_chestLock = new(244, 200, 76, 255);

    public static uint RepresentativeItemId(ItemCatalog catalog, CreativeCatalogCategory cat)
    {
        string preferred = cat switch
        {
            CreativeCatalogCategory.BuildingAndStations => "wooden_chest",
            CreativeCatalogCategory.WeaponsAndTools => "iron_sword",
            CreativeCatalogCategory.ArmorAndAccessories => "iron_chestplate",
            CreativeCatalogCategory.MaterialsAndOres => "gold_ingot",
            CreativeCatalogCategory.FoodAndAlchemy => "minor_health_potion",
            CreativeCatalogCategory.TomesAndSpecial => "enchant_scroll_greater",
            CreativeCatalogCategory.All or CreativeCatalogCategory.SurvivalInventory => string.Empty,
            _ => string.Empty,
        };

        if (preferred.Length > 0 && catalog.TryGetByCode(preferred, out ItemCatalogEntry? hit) && hit is not null)
        {
            return hit.Id;
        }

        ReadOnlySpan<ItemCatalogEntry> all = catalog.All;
        for (int i = 0; i < all.Length; i++)
        {
            if (CreativeCatalogState.MatchesCategory(all[i], cat))
            {
                return all[i].Id;
            }
        }

        return 0U;
    }

    public static void DrawMagnifier(GeometryBatch batch, Vector2 center, float radius, ColorRgba color, float thickness)
    {
        Vector2 lens = center - new Vector2(radius * 0.25f, radius * 0.25f);
        batch.DrawCircle(lens, radius, color, 14, thickness);
        Vector2 handle = Vector2.Normalize(Vector2.One);
        batch.DrawLine(lens + (handle * (radius * 0.85f)), lens + (handle * (radius * 2f)), color, thickness * 1.15f);
    }

    public static void DrawChest(GeometryBatch batch, Vector2 center, float size)
    {
        float w = size * 0.82f;
        float h = size * 0.72f;
        RectangleF body = new(center.X - (w * 0.5f), center.Y - (h * 0.5f), w, h);
        batch.FillRectangle(in body, s_chestWood);
        batch.FillRectangle(new RectangleF(body.X, body.Y, body.Width, h * 0.36f), s_chestLid);
        batch.DrawRectangle(in body, s_chestTrim, 1.5f);
        float lockW = MathF.Max(3f, w * 0.2f);
        float lockH = MathF.Max(4f, h * 0.28f);
        batch.FillRectangle(new RectangleF(center.X - (lockW * 0.5f), body.Y + (h * 0.24f), lockW, lockH), s_chestLock);
    }
}
