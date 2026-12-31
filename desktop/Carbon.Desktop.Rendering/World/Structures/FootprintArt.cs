// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Rendering.Rigs;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>What the placement ghost and the building sites both draw over a footprint.</summary>
internal static class FootprintArt
{
    private static readonly ColorRgba s_textOutline = new(10, 12, 18, 255);

    /// <summary>
    /// Draws a piece of art once, at its anchor, in the facing <paramref name="rotation"/> gives it: the same drawing as the
    /// baked tile.
    /// </summary>
    public static void Draw(
        GeometryBatch batch,
        IVectorArtLibrary? art,
        StructureKind type,
        StructureRotation rotation,
        StructureCategory category,
        int anchorX,
        int anchorY,
        float tileSize,
        byte alpha)
    {
        if (art is null || !art.TryGetStructure((byte)type, out CompiledStructureArt? structArt) || structArt.Shapes.Length == 0)
        {
            return;
        }

        StructureDrawing drawing = StructureDrawing.Of(structArt, rotation, category, open: false);
        DrawTurned(batch, drawing.Shapes, in drawing, new Vector2(anchorX * tileSize, anchorY * tileSize), tileSize, alpha);
    }

    /// <summary>
    /// Draws <paramref name="shapes"/>, authored like those of <paramref name="drawing"/>, over its footprint at
    /// <paramref name="origin"/>.
    /// </summary>
    public static void DrawTurned(
        GeometryBatch batch, CompiledVectorShape[] shapes, in StructureDrawing drawing, Vector2 origin, float tileSize, byte alpha)
    {
        BonePose pose = TurnedPose(in drawing);
        float scale = tileSize / 32f;
        ShapePlacement at = new(Vector2.Zero, in pose, origin, scale, scale);
        ShapeColouring colouring = new(0f, alpha);
        ShapeListPainter.Draw(batch, shapes, in at, in colouring);
    }

    // The footprint turn of the baked tile, as a pose.
    private static BonePose TurnedPose(in StructureDrawing drawing)
    {
        // Where the turned art's own origin lands is the push the pose needs after rotating about it.
        Vector2 push = new FootprintTurn(drawing.TilesWide * 32f, drawing.TilesHigh * 32f, drawing.Turns).Apply(Vector2.Zero);
        BonePose pose = BonePose.Identity;
        pose.RotRad = drawing.Turns * (MathF.PI / 2f);
        pose.Dx = push.X;
        pose.Dy = push.Y;
        return pose;
    }

    /// <summary>Draws the outline of a rectangle in dashes.</summary>
    public static void DrawDashedRectangle(GeometryBatch batch, RectangleF rect, ColorRgba color, float thickness, float dash, float gap)
    {
        DrawDashedLine(batch, new Vector2(rect.X, rect.Y), new Vector2(rect.X + rect.Width, rect.Y), color, thickness, dash, gap);
        DrawDashedLine(batch, new Vector2(rect.X + rect.Width, rect.Y), new Vector2(rect.X + rect.Width, rect.Y + rect.Height), color, thickness, dash, gap);
        DrawDashedLine(batch, new Vector2(rect.X + rect.Width, rect.Y + rect.Height), new Vector2(rect.X, rect.Y + rect.Height), color, thickness, dash, gap);
        DrawDashedLine(batch, new Vector2(rect.X, rect.Y + rect.Height), new Vector2(rect.X, rect.Y), color, thickness, dash, gap);
    }

    /// <summary>Draws an outlined label, centred <paramref name="offsetY"/> units over a point of the screen.</summary>
    public static void DrawCenteredLabel(
        SpriteBatch spriteBatch, BitmapFont font, OverlayScale scale, Vector2 screenTop, ReadOnlySpan<char> label, ColorRgba color, float offsetY)
    {
        TextMeasureOutcome size = font.MeasureString(label, TextLayoutOptions.Default, 1f);
        Vector2 at = scale.Units(screenTop.X - (size.Width * scale.Pixels * 0.5f), screenTop.Y - scale.Round(offsetY) - scale.Span(size.Height));
        spriteBatch.DrawOutlinedString(font, label, at, color, s_textOutline, 1f);
    }

    /// <summary>Shrinks a rectangle on every side.</summary>
    public static RectangleF Inset(RectangleF rect, float by) =>
        new(rect.X + by, rect.Y + by, MathF.Max(0f, rect.Width - (2f * by)), MathF.Max(0f, rect.Height - (2f * by)));

    private static void DrawDashedLine(GeometryBatch batch, Vector2 a, Vector2 b, ColorRgba color, float thickness, float dash, float gap)
    {
        float length = Vector2.Distance(a, b);
        if (length < 0.01f)
        {
            return;
        }

        Vector2 dir = (b - a) / length;
        for (float t = 0f; t < length; t += dash + gap)
        {
            float end = MathF.Min(length, t + dash);
            batch.DrawLine(a + (dir * t), a + (dir * end), color, thickness);
        }
    }
}
