// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.VectorArt.Rendering.Rigs;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Definitions;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// <c>item_families_*.bmp</c> (prompt 310): every item beside the ones it is told apart from, each in colour at 44 px, in
/// solid black, and on grass, stone and snow at the size it lies on the ground, painted by the game's own classes; and
/// <c>item_held.bmp</c>: the hero with each weapon and tool in hand.
/// </summary>
internal sealed class ItemLookSheet : IShowcaseSheet
{
    private const int Columns = 5;
    private const int Rows = 11;
    private const float CellWidth = 254f;
    private const float CellHeight = 62f;
    private const float Top = 34f;
    private const float Icon = 44f;
    private const float HeldZoom = 2.4f;
    private const int HeldColumns = 8;

    private static readonly Vector2 s_heldCell = new(60f, 58f);
    private static readonly ColorRgba s_grass = new(58, 92, 60, 255);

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

        DrawHeld(surface, items);
    }

    private static void DrawHeld(SheetSurface surface, ReadOnlySpan<ItemArchetype> items)
    {
        if (surface.Art.DefaultCharacterRig is not { } rig)
        {
            return;
        }

        surface.Clear(SheetColours.Page);
        GeometryBatch geometry = surface.Geometry;
        geometry.Begin(Matrix4x4.CreateScale(HeldZoom, HeldZoom, 1f) * surface.Screen);
        geometry.MinLineThickness = 1f;
        int shown = 0;
        foreach (ItemArchetype item in items)
        {
            if (item.Category is not (ItemCategory.Weapon or ItemCategory.Tool) ||
                !surface.Art.TryGetItem(item.Id, out CompiledItemVectorArt? art) || !art.IsHeldVisible)
            {
                continue;
            }

            Vector2 cell = new(shown % HeldColumns * s_heldCell.X, shown / HeldColumns * s_heldCell.Y);
            geometry.FillRectangle(new RectangleF(cell.X + 1f, cell.Y + 1f, s_heldCell.X - 2f, s_heldCell.Y - 2f), s_grass);
            VectorRigRenderer.DrawEntityRig(
                geometry,
                rig,
                cell + new Vector2(s_heldCell.X * 0.45f, s_heldCell.Y - 8f),
                Direction8.SouthEast,
                "idle",
                0.3f,
                isNormalized: false,
                equippedItem: art,
                equipment: new VisualEquipmentLoadout(0, 0, 0, 0, (ushort)item.Id, 0, 0),
                art: surface.Art);
            shown++;
        }

        geometry.MinLineThickness = 0f;
        geometry.End();
        surface.Save("item_held.bmp");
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
                ItemShapePainter.Draw(surface.Geometry, art, centre + new Vector2(Icon + 2f, 0f), Icon / 20f, 0f, in black);
            }
        }

        surface.Geometry.End();
    }
}
