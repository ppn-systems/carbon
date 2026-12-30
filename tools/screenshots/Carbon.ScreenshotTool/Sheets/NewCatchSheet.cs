// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Definitions;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// The fish, the rubbish and the bait of ADR-209 (``new_catches.bmp`` from ``--showcase``): each icon enlarged and, under
/// it, at the size a bag slot draws it.
/// </summary>
internal sealed class NewCatchSheet : IShowcaseSheet
{
    private const uint FirstId = 533U;
    private const uint LastId = 553U;
    private const int Columns = 7;
    private const float Large = 120f;
    private const float InSlot = 36f;

    public void Draw(SheetSurface surface)
    {
        GeometryBatch geom = surface.Geometry;
        surface.Clear(new Vector4(0.09f, 0.11f, 0.15f, 1.0f));
        geom.Begin(surface.Screen);
        for (uint id = FirstId; id <= LastId; id++)
        {
            Vector2 centre = Centre(id);
            geom.FillRectangle(new RectangleF(centre.X - 68f, centre.Y - 68f, 136f, 136f), new ColorRgba(26, 32, 46, 230));
            geom.FillRectangle(new RectangleF(centre.X - 24f, centre.Y + 74f, 48f, 48f), new ColorRgba(26, 32, 46, 230));
            if (surface.Art.TryGetItem(id, out CompiledItemVectorArt? art))
            {
                VectorRigRenderer.DrawItemIcon(geom, art, centre, Large);
                VectorRigRenderer.DrawItemIcon(geom, art, centre + new Vector2(0f, 98f), InSlot);
            }
        }

        geom.End();
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        foreach (ItemArchetype item in surface.Items.Items.All)
        {
            if (item.Id is >= FirstId and <= LastId)
            {
                Vector2 centre = Centre(item.Id);
                surface.CentredLabel(item.DisplayName, centre.X, centre.Y + 126f, SheetColours.White, 0.7f);
            }
        }

        surface.Sprites.End();
        surface.Save("new_catches.bmp");
    }

    // Seven to a row: fish, fish, then what else comes up and goes on the hook.
    private static Vector2 Centre(uint id)
    {
        int index = (int)(id - FirstId);
        return new Vector2(100f + (index % Columns * 180f), 90f + (index / Columns * 224f));
    }
}
