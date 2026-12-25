// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.World.Farming;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Maps.Building.Structures;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The field film pages of <c>--showcase</c> (prompt 187), painted by the game's own classes: every crop at every stage
/// in colour and in solid black, wet, drying and dry fields, a gust in four pictures, the spray of a sprinkler and the
/// forms of the Low preset.
/// </summary>
internal static class CropSheet
{
    // World units are scaled by this, so a cell of 1.5 units is a block of 4 or 6 screen pixels.
    private const float CropScale = 3f;
    private const float FieldScale = 2f;
    private const float Pixel = 1.5f;
    private const float Tile = 32f;

    private static readonly ColorRgba s_soil = new(107, 68, 38, 255);
    private static readonly ColorRgba s_paper = new(214, 210, 200, 255);
    private static readonly ColorRgba s_black = new(0, 0, 0, 255);
    private static readonly ColorRgba s_grass = new(84, 128, 62, 255);
    private static readonly ColorRgba s_text = new(236, 240, 245, 255);

    // The stage and share that show each column: mounds, sprout, young and taller, grown and taller, ripe.
    private static readonly (string Name, int Stage, float Share)[] s_looks =
    [
        ("mounds", 0, 0f), ("sprout", 0, 0.5f), ("young", 1, 0f), ("taller", 1, 0.5f), ("grown", 2, 0f), ("taller", 2, 0.5f), ("ripe", 3, 0f),
    ];

    private static readonly CropKind[] s_crops =
        [CropKind.Wheat, CropKind.Carrot, CropKind.Potato, CropKind.Tomato, CropKind.Pumpkin, CropKind.Moonflower];

    /// <summary>Writes <c>crops.bmp</c> and <c>crops_field.bmp</c>.</summary>
    public static void Render(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string outputDir)
    {
        RenderCrops(window, geom, sprites, font, ortho, Path.Combine(outputDir, "crops.bmp"));
        RenderFields(window, geom, sprites, font, art, ortho, Path.Combine(outputDir, "crops_field.bmp"));
    }

    private static void RenderCrops(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, Matrix4x4 ortho, string path)
    {
        const float CellWidth = 29f;
        const float CellHeight = 36f;
        const float BlackLeft = 640f / CropScale;
        Clear(window);
        geom.MinLineThickness = Pixel;
        geom.Begin(Matrix4x4.CreateScale(CropScale) * ortho);
        geom.FillRectangle(new RectangleF(6f, 14f, CellWidth * s_looks.Length, CellHeight * s_crops.Length), s_soil);
        geom.FillRectangle(new RectangleF(BlackLeft, 14f, CellWidth * s_looks.Length, CellHeight * s_crops.Length), s_paper);
        for (int row = 0; row < s_crops.Length; row++)
        {
            for (int column = 0; column < s_looks.Length; column++)
            {
                CropLook look = CropArt.LookOf(s_crops[row], s_looks[column].Stage, s_looks[column].Share);
                Vector2 root = new(6f + (CellWidth * (column + 0.5f)), 14f + (CellHeight * (row + 1)) - 5f);
                CropPainter.Draw(geom, in look, root, lean: 0);
                DrawSilhouette(geom, in look, new Vector2(BlackLeft - 6f, 0f) + root);
            }
        }

        geom.End();
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        for (int column = 0; column < s_looks.Length; column++)
        {
            float x = (6f + (CellWidth * column) + 3f) * CropScale;
            sprites.DrawOutlinedString(font, s_looks[column].Name, new Vector2(x, 16f), s_text, s_black, 1, 0.8f);
            sprites.DrawOutlinedString(font, s_looks[column].Name, new Vector2(x + ((BlackLeft - 6f) * CropScale), 16f), s_text, s_black, 1, 0.8f);
        }

        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
        geom.MinLineThickness = 0f;
    }

    private static void DrawSilhouette(GeometryBatch geom, in CropLook look, Vector2 root)
    {
        Vector2 origin = WildPixels.Snap(root, Pixel);
        float cell = FieldCell.Of(geom);
        foreach (CropBlock block in look.Picture.Blocks)
        {
            CropBlock at = look.Picture.Posed(in block, lean: 0, look.Taller);
            WildPixels.Block(geom, origin, at.Column, at.Row, at.Columns, at.Rows, s_black, cell);
        }
    }

    private static void RenderFields(
        IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string path)
    {
        Matrix4x4 view = Matrix4x4.CreateScale(FieldScale) * ortho;
        Clear(window);
        geom.MinLineThickness = Pixel;
        geom.Begin(view);
        geom.FillRectangle(new RectangleF(0f, 0f, window.Width / FieldScale, window.Height / FieldScale), s_grass);

        // Wet, drying and dry.
        DrawField(geom, art, new Vector2(16f, 24f), 3, 3, 30, watered: true, minutes: 30, time: 0f, still: true);
        DrawField(geom, art, new Vector2(128f, 24f), 3, 3, 30, watered: true, minutes: 1, time: 0f, still: true);
        DrawField(geom, art, new Vector2(240f, 24f), 3, 3, 30, watered: false, minutes: 0, time: 0f, still: true);

        // The Low preset: no least line width.
        geom.MinLineThickness = 0f;
        DrawField(geom, art, new Vector2(400f, 24f), 3, 3, 30, watered: true, minutes: 30, time: 0f, still: true);
        Sprinkler(geom, art, new Vector2(544f, 56f), 0f, still: true);
        geom.MinLineThickness = Pixel;

        // A gust passing four times a third of a second apart.
        for (int i = 0; i < 4; i++)
        {
            DrawField(geom, art, new Vector2(16f + (156f * i), 148f), 4, 2, 10, watered: false, minutes: 0, time: 0.6f + (i * 0.33f), still: false);
        }

        // The spray at 0, 200 and 400 ms.
        for (int i = 0; i < 3; i++)
        {
            Sprinkler(geom, art, new Vector2(64f + (200f * i), 280f), i * 0.2f, still: false);
        }

        geom.End();
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        Label(sprites, font, "watered", 16f, 24f);
        Label(sprites, font, "last minute", 128f, 24f);
        Label(sprites, font, "dry", 240f, 24f);
        Label(sprites, font, "Low: field and spray", 400f, 24f);
        Label(sprites, font, "a gust, every 0.33 s", 16f, 148f);
        Label(sprites, font, "spray at 0, 200 and 400 ms", 16f, 232f);
        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
        geom.MinLineThickness = 0f;
    }

    // A field of plots side by side; the crops run through every kind and the stages from young to ripe.
    private static void DrawField(
        GeometryBatch geom, VectorArtLibrary art, Vector2 corner, int columns, int rows, int first, bool watered, int minutes, float time, bool still)
    {
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                Vector2 origin = corner + new Vector2(x * Tile, y * Tile);
                PlotSides sides = (y > 0 ? PlotSides.North : PlotSides.None) | (x < columns - 1 ? PlotSides.East : PlotSides.None) |
                    (y < rows - 1 ? PlotSides.South : PlotSides.None) | (x > 0 ? PlotSides.West : PlotSides.None);
                int index = first + (y * columns) + x;
                FarmPlotView plot = new(
                    index, y, s_crops[index % s_crops.Length], 1 + (index % 3), watered, WaterMinutes: minutes);
                DrawStructure(geom, art, StructureKind.FarmPlot, origin);
                FieldSoil.Draw(geom, in plot, sides, origin, Tile);
                PlotCrops.Draw(geom, in plot, origin, Tile, time, still);
            }
        }
    }

    private static void Sprinkler(GeometryBatch geom, VectorArtLibrary art, Vector2 origin, float time, bool still)
    {
        for (int y = -1; y <= 1; y++)
        {
            for (int x = -1; x <= 1; x++)
            {
                Vector2 at = origin + new Vector2(x * Tile, y * Tile);
                if (x != 0 || y != 0)
                {
                    FarmPlotView plot = new(x, y, CropKind.None, 0, Watered: true, WaterMinutes: 0, Sprinkled: true);
                    PlotSides sides = (y > -1 ? PlotSides.North : PlotSides.None) | (x < 1 ? PlotSides.East : PlotSides.None) |
                        (y < 1 ? PlotSides.South : PlotSides.None) | (x > -1 ? PlotSides.West : PlotSides.None);
                    DrawStructure(geom, art, StructureKind.FarmPlot, at);
                    FieldSoil.Draw(geom, in plot, sides, at, Tile);
                }
            }
        }

        DrawStructure(geom, art, StructureKind.Sprinkler, origin);
        SprinklerSpray.Draw(geom, origin + new Vector2(0.5f * Tile, 0.25f * Tile), 1, Tile, time, still);
    }

    private static void DrawStructure(GeometryBatch geom, VectorArtLibrary art, StructureKind kind, Vector2 origin)
    {
        if (!art.TryGetStructure((byte)kind, out CompiledStructureArt? structure))
        {
            return;
        }

        BonePose pose = BonePose.Identity;
        foreach (CompiledVectorShape shape in structure.Shapes)
        {
            RigShapePainter.DrawShapeAt(geom, in shape, in pose, origin, 1f, 1f);
        }
    }

    private static void Clear(IGameWindow window)
    {
        window.Device.SetClearColor(new Vector4(0.07f, 0.09f, 0.12f, 1.0f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);
    }

    private static void Label(SpriteBatch sprites, BitmapFont font, string text, float x, float y) =>
        sprites.DrawOutlinedString(font, text, new Vector2(x * FieldScale, (y * FieldScale) - 20f), s_text, s_black, 1, 0.9f);
}
