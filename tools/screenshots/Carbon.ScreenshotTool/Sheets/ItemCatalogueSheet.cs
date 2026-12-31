// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Definitions;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>Every item, 48 to a page (<c>items_showcase.bmp</c>, <c>items_showcase_2.bmp</c>, ...), with the tier backdrop.</summary>
internal sealed class ItemCatalogueSheet : IShowcaseSheet
{
    private const int Columns = 8;
    private const int PerPage = 48;

    // One label size for every item; a name wider than its column wraps at the space nearest its middle
    // instead of shrinking, so neighbouring labels never touch.
    private const float LabelScale = 0.8f;
    private const float LabelWidth = 132f;
    private const float LineStep = 13f;

    public void Draw(SheetSurface surface)
    {
        ReadOnlySpan<ItemArchetype> all = surface.Items.Items.All;
        int pages = (all.Length + PerPage - 1) / PerPage;
        for (int page = 0; page < pages; page++)
        {
            int first = page * PerPage;
            ReadOnlySpan<ItemArchetype> shown = all.Slice(first, Math.Min(PerPage, all.Length - first));
            surface.Clear(new Vector4(0.09f, 0.11f, 0.15f, 1.0f));
            DrawCells(surface, shown);

            surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
            string title = $"CARBON ITEM CATALOG ({all.Length} ITEMS)  PAGE {page + 1}/{pages}";
            surface.Label(title, new Vector2(28f, 24f), SheetColours.Gold, 1.4f);
            for (int i = 0; i < shown.Length; i++)
            {
                DrawName(surface, shown[i].DisplayName, Centre(i) + new Vector2(0f, 36f));
            }

            surface.Sprites.End();
            surface.Save(page == 0 ? "items_showcase.bmp" : $"items_showcase_{page + 1}.bmp");
        }
    }

    // A grid of 8 columns of 150px, rows of 104px (box 64px, then up to two label lines).
    private static Vector2 Centre(int index) => new(76f + (index % Columns * 150f), 108f + (index / Columns * 104f));

    private static void DrawCells(SheetSurface surface, ReadOnlySpan<ItemArchetype> items)
    {
        surface.Geometry.Begin(surface.Screen);
        for (int i = 0; i < items.Length; i++)
        {
            Vector2 centre = Centre(i);
            RectangleF box = new(centre.X - 32f, centre.Y - 32f, 64f, 64f);
            surface.Geometry.FillRectangle(box, new ColorRgba(26, 32, 46, 230));
            surface.Geometry.DrawRectangle(box, new ColorRgba(71, 85, 105, 255), 1.5f);
            if (surface.Art.TryGetItem(items[i].Id, out CompiledItemVectorArt? art))
            {
                VectorRigRenderer.DrawItemIcon(surface.Geometry, art, centre, 50f);
            }
        }

        surface.Geometry.End();
    }

    private static void DrawName(SheetSurface surface, string name, Vector2 at)
    {
        if (surface.Fonts.Ui.MeasureString(name, scale: LabelScale).Width <= LabelWidth)
        {
            surface.CentredLabel(name, at.X, at.Y, SheetColours.White, LabelScale);
            return;
        }

        int split = -1;
        for (int i = 0; i < name.Length; i++)
        {
            if (name[i] == ' ' && (split < 0 || Math.Abs(i - (name.Length / 2)) < Math.Abs(split - (name.Length / 2))))
            {
                split = i;
            }
        }

        if (split < 0)
        {
            float narrower = LabelScale * LabelWidth / surface.Fonts.Ui.MeasureString(name, scale: LabelScale).Width;
            surface.CentredLabel(name, at.X, at.Y, SheetColours.White, narrower);
            return;
        }

        surface.CentredLabel(name[..split], at.X, at.Y, SheetColours.White, LabelScale);
        surface.CentredLabel(name[(split + 1)..], at.X, at.Y + LineStep, SheetColours.White, LabelScale);
    }
}
