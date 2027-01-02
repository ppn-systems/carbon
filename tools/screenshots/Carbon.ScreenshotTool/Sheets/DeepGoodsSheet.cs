// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Rendering;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Definitions;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// What the underworld gives (``deep_goods.bmp`` from ``--showcase``): its items in the two upper rows and older icons of
/// their like under them, each enlarged and at the size a bag slot draws it.
/// </summary>
internal sealed class DeepGoodsSheet : IShowcaseSheet
{
    private const int Columns = 7;
    private const float Large = 96f;
    private const float InSlot = 36f;

    private static readonly uint[] s_ids =
    [
        581U, 582U, 583U, 584U, 585U, 586U, 587U,
        588U, 589U, 590U, 591U, 592U, 593U, 594U,
        335U, 337U, 145U, 109U, 377U, 358U, 383U,
        355U, 309U, 310U, 7U, 356U, 160U, 311U,
    ];

    public void Draw(SheetSurface surface)
    {
        GeometryBatch geom = surface.Geometry;
        surface.Clear(new Vector4(0.09f, 0.11f, 0.15f, 1.0f));
        geom.Begin(surface.Screen);
        for (int i = 0; i < s_ids.Length; i++)
        {
            Vector2 centre = Centre(i);
            geom.FillRectangle(new RectangleF(centre.X - 55f, centre.Y - 55f, 110f, 110f), new ColorRgba(26, 32, 46, 230));
            geom.FillRectangle(new RectangleF(centre.X + 58f, centre.Y + 7f, 48f, 48f), new ColorRgba(26, 32, 46, 230));
            if (surface.Art.TryGetItem(s_ids[i], out CompiledItemVectorArt? art))
            {
                VectorRigRenderer.DrawItemIcon(geom, art, centre, Large);
                VectorRigRenderer.DrawItemIcon(geom, art, centre + new Vector2(82f, 31f), InSlot);
            }
        }

        geom.End();
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int i = 0; i < s_ids.Length; i++)
        {
            if (surface.Items.Items.TryGet(s_ids[i], out ItemArchetype? item))
            {
                Vector2 centre = Centre(i);
                surface.CentredLabel(item.DisplayName, centre.X + 20f, centre.Y + 70f, SheetColours.White, 0.65f);
            }
        }

        surface.Sprites.End();
        surface.Save("deep_goods.bmp");
    }

    private static Vector2 Centre(int index) =>
        new(75f + (index % Columns * 180f), 75f + (index / Columns * 166f) + (index >= 2 * Columns ? 24f : 0f));
}
