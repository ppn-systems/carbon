// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary><c>item_cells.bmp</c>: the item cells in their three sizes, each mark alone, then every mark at once (prompt 175).</summary>
internal sealed class ItemCellSheet : IShowcaseSheet
{
    private const float CellScale = 1.5f;

    private static readonly float[] s_sides = [ItemCell.Small, ItemCell.Medium, ItemCell.Large];

    public void Draw(SheetSurface surface)
    {
        surface.Clear(SheetColours.Page);
        using (NineSliceUiSkin skin = NineSliceUiSkin.Load(surface.Device))
        using (GameFontSet fonts = new(surface.Font))
        {
            DrawCells(surface, skin, fonts, States(surface.Items));
        }

        surface.Save("item_cells.bmp");
    }

    private static ItemCellState[] States(ItemRules rules)
    {
        uint chest = rules.ItemCatalog.ResolveId("iron_chestplate");
        uint logs = rules.ItemCatalog.ResolveId("wood_log");
        ItemCellState plain = ItemCellState.OfStack(rules, chest) with { Rarity = RarityPalette.Uncommon };
        ItemWear wear = new(0.3f, UiPalette.DangerText);
        return
        [
            new() { Empty = true },
            plain,
            plain with { Hover = true },
            plain with { Chosen = true },
            plain with { SetAside = true },
            plain with { Wear = wear },
            plain with { Level = 10 },
            ItemCellState.OfStack(rules, logs, 40),
            plain with { Favorite = true },
            plain with { Refused = true },
            new() { Locked = true },
            plain with { Level = 10, Wear = wear, Chosen = true, SetAside = true, Hover = true, Favorite = true },
        ];
    }

    private static void DrawCells(SheetSurface surface, NineSliceUiSkin skin, GameFontSet fonts, ItemCellState[] states)
    {
        Matrix4x4 larger = Matrix4x4.CreateScale(CellScale, CellScale, 1f) * surface.Screen;
        int count = s_sides.Length * states.Length;
        skin.PixelScale = CellScale;

        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: larger);
        for (int i = 0; i < count; i++)
        {
            RectangleF cell = Cell(i, states.Length);
            ItemCell.Draw(surface.Sprites, skin, in cell, in states[i % states.Length]);
        }

        surface.Sprites.End();
        surface.Geometry.Begin(larger);
        for (int i = 0; i < count; i++)
        {
            RectangleF cell = Cell(i, states.Length);
            ItemCell.DrawIcon(surface.Geometry, surface.Art, in cell, in states[i % states.Length], GearSamples.StillTime, GraphicsQuality.High);
        }

        surface.Geometry.End();
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: larger);
        for (int i = 0; i < count; i++)
        {
            RectangleF cell = Cell(i, states.Length);
            string? key = (i % states.Length) == states.Length - 1 ? "1" : null;
            ItemCell.DrawText(surface.Sprites, skin, fonts, in cell, in states[i % states.Length], key);
        }

        surface.Sprites.End();
        skin.PixelScale = 1f;
    }

    private static RectangleF Cell(int index, int perRow)
    {
        float side = s_sides[index / perRow];
        return new RectangleF(16f + (index % perRow * 66f), 24f + (index / perRow * 76f), side, side);
    }
}
