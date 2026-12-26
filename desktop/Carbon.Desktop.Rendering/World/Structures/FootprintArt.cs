// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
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
        BonePose pose = TurnedPose(in drawing);
        float scale = tileSize / 32f;
        Vector2 origin = new(anchorX * tileSize, anchorY * tileSize);
        for (int i = 0; i < drawing.Shapes.Length; i++)
        {
            RigShapePainter.DrawShapeAt(batch, in drawing.Shapes[i], in pose, origin, scale, scale, hitFlash: 0f, alpha: alpha);
        }
    }

    // The turn VectorMeshBaker gives a footprint: rotate about the anchor, then push the art back into the positive quadrant.
    private static BonePose TurnedPose(in StructureDrawing drawing)
    {
        float width = drawing.TilesWide * 32f;
        float height = drawing.TilesHigh * 32f;
        BonePose pose = BonePose.Identity;
        pose.RotRad = drawing.Turns * (MathF.PI / 2f);
        pose.Dx = drawing.Turns switch { 1 => height, 2 => width, _ => 0f };
        pose.Dy = drawing.Turns switch { 2 => height, 3 => width, _ => 0f };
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

    /// <summary>Draws an outlined label, centred over a point of the world.</summary>
    public static void DrawCenteredLabel(SpriteBatch spriteBatch, BitmapFont font, CameraRig2D cameraRig, Vector2 worldTop, ReadOnlySpan<char> label, ColorRgba color, float offsetY)
    {
        Vector2 screen = cameraRig.Camera.WorldToScreen(in worldTop);
        TextMeasureOutcome size = font.MeasureString(label, TextLayoutOptions.Default, 1f);
        spriteBatch.DrawOutlinedString(
            font,
            label,
            new Vector2(MathF.Floor(screen.X - (size.Width * 0.5f)), MathF.Floor(screen.Y - offsetY - size.Height)),
            color,
            s_textOutline,
            1,
            1f);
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
