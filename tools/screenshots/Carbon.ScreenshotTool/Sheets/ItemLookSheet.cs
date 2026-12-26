// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Definitions;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// <c>item_families_*.bmp</c> (prompt 310): every item beside the ones it is told apart from, each in colour at 44 px, in
/// solid black, and on grass, stone and snow at the size it lies on the ground, painted by the game's own classes.
/// </summary>
internal sealed class ItemLookSheet : IShowcaseSheet
{
    private const int Columns = 5;
    private const int Rows = 11;
    private const float CellWidth = 254f;
    private const float CellHeight = 62f;
    private const float Top = 34f;
    private const float Icon = 44f;

    private static readonly ColorRgba s_slot = new(26, 32, 46, 255);
    private static readonly ColorRgba s_black = new(0, 0, 0, 255);
    private static readonly ColorRgba s_paper = new(150, 160, 170, 255);

    public void Draw(SheetSurface surface)
    {
        ItemArchetype[] items = [.. surface.Items.Items.All.ToArray()
            .OrderBy(i => i.Category).ThenBy(i => FamilyOf(i.Code), StringComparer.Ordinal).ThenBy(i => i.Id)];
        int perPage = Columns * Rows;
        int pages = (items.Length + perPage - 1) / perPage;
        for (int page = 0; page < pages; page++)
        {
            ReadOnlySpan<ItemArchetype> shown = items.AsSpan(page * perPage, Math.Min(perPage, items.Length - (page * perPage)));
            surface.Clear(SheetColours.Page);
            DrawIcons(surface, shown);
            DropSample.DrawOnGround(surface, shown, Cells(shown.Length));
            surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
            surface.Label(
                string.Create(CultureInfo.InvariantCulture, $"ITEMS BY FAMILY  PAGE {page + 1}/{pages}  (colour, black, ground size)"),
                new Vector2(8f, 6f), SheetColours.Gold, 1f);
            for (int i = 0; i < shown.Length; i++)
            {
                RectangleF cell = Cell(i);
                surface.Label(shown[i].Code, new Vector2(cell.X, cell.Y + Icon), SheetColours.White, 0.55f);
            }

            surface.Sprites.End();
            surface.Save(string.Create(CultureInfo.InvariantCulture, $"item_families_{page + 1}.bmp"));
        }
    }

    // The word an item shares with its kin: "sword" of wood_sword, "scroll" of scroll_arcane_nova, "gem" of ruby_2.
    private static string FamilyOf(string code)
    {
        string[] words = code.Split('_');
        if (words.Length > 1 && int.TryParse(words[^1], CultureInfo.InvariantCulture, out _))
        {
            return "gem";
        }

        return code.StartsWith("scroll_", StringComparison.Ordinal) ? "scroll" : words[^1];
    }

    private static RectangleF Cell(int index) =>
        new(8f + (index % Columns * CellWidth), Top + (index / Columns * CellHeight), CellWidth - 6f, CellHeight - 4f);

    private static RectangleF[] Cells(int count) => [.. Enumerable.Range(0, count).Select(Cell)];

    private static void DrawIcons(SheetSurface surface, ReadOnlySpan<ItemArchetype> items)
    {
        surface.Geometry.Begin(surface.Screen);
        for (int i = 0; i < items.Length; i++)
        {
            RectangleF cell = Cell(i);
            surface.Geometry.FillRectangle(new RectangleF(cell.X, cell.Y, Icon, Icon), s_slot);
            surface.Geometry.FillRectangle(new RectangleF(cell.X + Icon + 2f, cell.Y, Icon, Icon), s_paper);
            if (surface.Art.TryGetItem(items[i].Id, out CompiledItemVectorArt? art))
            {
                Vector2 centre = new(cell.X + (Icon * 0.5f), cell.Y + (Icon * 0.5f));
                VectorRigRenderer.DrawItemIcon(surface.Geometry, art, centre, Icon);
                ItemArtTint black = ItemArtTint.Silhouette(s_black);
                RigShapePainter.DrawItemShapes(surface.Geometry, art, centre + new Vector2(Icon + 2f, 0f), Icon / 20f, 0f, in black);
            }
        }

        surface.Geometry.End();
    }
}
