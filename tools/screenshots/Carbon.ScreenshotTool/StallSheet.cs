// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Maps.Building.Structures;

namespace Carbon.ScreenshotTool;

/// <summary>
/// <c>stall_facings.bmp</c> from <c>--showcase</c>: the market stall in its four facings on its footprint, placed in the
/// upper row and as a placement ghost in the lower one, both drawn as the world draws them.
/// </summary>
internal static class StallSheet
{
    private const float Zoom = 3f;
    private const float Tile = 32f;

    private static readonly ColorRgba s_backdrop = new(96, 108, 92, 255);
    private static readonly ColorRgba s_footprint = new(255, 255, 255, 40);

    private static readonly (StructureRotation Rotation, string Name)[] s_facings =
        [(StructureRotation.North, "south"), (StructureRotation.East, "west"), (StructureRotation.South, "north"), (StructureRotation.West, "east")];

    /// <summary>Renders the sheet into <paramref name="outputDir"/>.</summary>
    public static void Render(
        IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string outputDir)
    {
        if (!StructureCatalog.LoadEmbedded().TryGet(StructureKind.MarketStall, out StructureDefinition stall))
        {
            return;
        }

        window.Device.SetClearColor(new Vector4(s_backdrop.R / 255f, s_backdrop.G / 255f, s_backdrop.B / 255f, 1f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * ortho);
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
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        for (int i = 0; i < s_facings.Length; i++)
        {
            Vector2 at = new((1 + (i * 3)) * Tile * Zoom, 24f);
            sprites.DrawOutlinedString(font, "front " + s_facings[i].Name, at, ColorRgba.White, ColorRgba.Black, 1, 1f);
        }

        sprites.DrawOutlinedString(font, "placed above, ghost below", new Vector2(8f, window.Height - 32f), ColorRgba.White, ColorRgba.Black, 1, 1f);
        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, Path.Combine(outputDir, "stall_facings.bmp"));
    }
}
