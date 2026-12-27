// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Maps.Building.Structures;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// <c>stall_facings.bmp</c> from <c>--showcase</c>: the market stall in its four facings on its footprint, placed in the
/// upper row and as a placement ghost in the lower one, both drawn as the world draws them.
/// </summary>
internal sealed class StallSheet : IShowcaseSheet
{
    private const float Zoom = 3f;
    private const float Tile = 32f;

    private static readonly ColorRgba s_backdrop = new(96, 108, 92, 255);
    private static readonly ColorRgba s_footprint = new(255, 255, 255, 40);

    private static readonly (StructureRotation Rotation, string Name)[] s_facings =
        [(StructureRotation.North, "south"), (StructureRotation.East, "west"), (StructureRotation.South, "north"), (StructureRotation.West, "east")];

    public void Draw(SheetSurface surface)
    {
        GeometryBatch geom = surface.Geometry;
        SpriteBatch sprites = surface.Sprites;
        VectorArtLibrary art = surface.Art;
        if (!StructureCatalog.LoadEmbedded().TryGet(StructureKind.MarketStall, out StructureDefinition stall))
        {
            return;
        }

        surface.Clear(s_backdrop);
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * surface.Screen);
        for (int row = 0; row < 2; row++)
        {
            for (int i = 0; i < s_facings.Length; i++)
            {
                StructureRotation rotation = s_facings[i].Rotation;
                bool sideways = rotation is StructureRotation.East or StructureRotation.West;
                int x = 1 + (i * 3);
                int y = 1 + (row * 3);
                geom.FillRectangle(new RectangleF(x * Tile, y * Tile, (sideways ? 1 : 2) * Tile, (sideways ? 2 : 1) * Tile), s_footprint);
                FootprintArt.Draw(geom, art, StructureKind.MarketStall, rotation, stall.Category, x, y, Tile, row == 0 ? (byte)255 : (byte)128);
            }
        }

        geom.End();
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int i = 0; i < s_facings.Length; i++)
        {
            Vector2 at = new((1 + (i * 3)) * Tile * Zoom, 24f);
            surface.Label("front " + s_facings[i].Name, at, ColorRgba.White, 1f);
        }

        surface.Label("placed above, ghost below", new Vector2(8f, surface.Height - 32f), ColorRgba.White, 1f);
        sprites.End();
        surface.Save("stall_facings.bmp");
    }
}
