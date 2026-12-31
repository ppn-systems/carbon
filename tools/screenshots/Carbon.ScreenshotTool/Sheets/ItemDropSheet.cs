// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// <c>item_drops.bmp</c> (prompt 310): stacks of 1, 2, 9, 10 and 99 pieces on the ground, with Low beside them, and
/// leather, crystal and iron forged to +0, +4, +6 and +7 in a slot and on the ground.
/// </summary>
internal sealed class ItemDropSheet : IShowcaseSheet
{
    private const float Column = 70f;
    private const float Row = 62f;
    private const float Slot = 56f;

    private static readonly int[] s_counts = [1, 2, 9, 10, 99];
    private static readonly string[] s_stacked = ["wood_log", "iron_ore", "berries", "copper_ingot", "wolf_fang"];
    private static readonly string[] s_forged = ["leather_tunic", "leather_boots", "crystal_robe", "crystal_treads", "iron_chestplate", "iron_boots"];
    private static readonly byte[] s_levels = [0, 4, 6, 7];

    public void Draw(SheetSurface surface)
    {
        surface.Clear(SheetColours.Page);
        DrawStacks(surface);
        DrawForged(surface);
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label("STACKS OF 1, 2, 9, 10, 99 (LAST COLUMN: 99 ON LOW)", new Vector2(8f, 8f), SheetColours.Gold, 0.8f);
        surface.Label("FORGED +0 +4 +6 +7", new Vector2(520f, 8f), SheetColours.Gold, 0.8f);
        for (int i = 0; i < s_counts.Length; i++)
        {
            surface.Label(s_counts[i].ToString(CultureInfo.InvariantCulture), new Vector2(60f + (i * Column), 26f), SheetColours.White, 0.8f);
        }

        surface.Sprites.End();
        surface.Save("item_drops.bmp");
    }

    private static void DrawStacks(SheetSurface surface)
    {
        DropSample.Begin(surface);
        for (int row = 0; row < s_stacked.Length; row++)
        {
            ushort item = (ushort)surface.Items.ItemCatalog.ResolveId(s_stacked[row]);
            for (int column = 0; column <= s_counts.Length; column++)
            {
                bool low = column == s_counts.Length;
                Vector2 corner = new(36f + (column * Column), 44f + (row * Row));
                DropSample.Draw(
                    surface, corner, new Vector2(Column - 4f, Row - 4f), DropSample.Grounds[row % DropSample.Grounds.Length], item,
                    low ? s_counts[^1] : s_counts[column], ItemRarity.Common, plain: low);
            }
        }

        // Piles of currency, and the rarities a stack can have.
        DropSample.Draw(surface, new Vector2(36f, 44f + (5 * Row)), new Vector2(Column - 4f, Row - 4f), DropSample.Grounds[0], 0, 250,
            ItemRarity.Common, currency: LootCurrency.Gold);
        DropSample.Draw(surface, new Vector2(36f + Column, 44f + (5 * Row)), new Vector2(Column - 4f, Row - 4f), DropSample.Grounds[1], 0, 5,
            ItemRarity.Common, currency: LootCurrency.Diamond);
        ushort ingot = (ushort)surface.Items.ItemCatalog.ResolveId("copper_ingot");
        ItemRarity[] rarities = [ItemRarity.Uncommon, ItemRarity.Rare, ItemRarity.Epic, ItemRarity.Legendary];
        for (int i = 0; i < rarities.Length; i++)
        {
            DropSample.Draw(surface, new Vector2(36f + ((2 + i) * Column), 44f + (5 * Row)), new Vector2(Column - 4f, Row + 20f),
                DropSample.Grounds[0], ingot, 10, rarities[i]);
        }

        DropSample.End(surface);
    }

    private static void DrawForged(SheetSurface surface)
    {
        surface.Geometry.Begin(surface.Screen);
        for (int row = 0; row < s_forged.Length; row++)
        {
            uint item = surface.Items.ItemCatalog.ResolveId(s_forged[row]);
            for (int column = 0; column < s_levels.Length; column++)
            {
                RectangleF cell = new(520f + (column * (Slot + 8f)), 30f + (row * (Slot + 8f)), Slot, Slot);
                surface.Geometry.FillRectangle(cell, new ColorRgba(26, 32, 46, 255));
                if (surface.Art.TryGetItem(item, out CompiledItemVectorArt? art))
                {
                    GearIcon.Draw(surface.Geometry, art, new Vector2(cell.X + (Slot * 0.5f), cell.Y + (Slot * 0.5f)), 44f, s_levels[column],
                        EnchantGlow.None, GearSamples.StillTime, GraphicsQuality.High);
                }
            }
        }

        surface.Geometry.End();
        DropSample.Begin(surface);
        for (int row = 0; row < s_forged.Length; row++)
        {
            ushort item = (ushort)surface.Items.ItemCatalog.ResolveId(s_forged[row]);
            for (int column = 0; column < s_levels.Length; column++)
            {
                Vector2 corner = new(790f + (column * 62f), 30f + (row * (Slot + 8f)));
                DropSample.Draw(surface, corner, new Vector2(58f, Slot), DropSample.Grounds[row % DropSample.Grounds.Length], item, 1,
                    ItemRarity.Common, s_levels[column]);
            }
        }

        DropSample.End(surface);
    }
}
