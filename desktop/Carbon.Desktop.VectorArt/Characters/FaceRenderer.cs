// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// The eyes, brows and mouth of a modular character, as its <see cref="FaceExpression"/> has them.
/// </summary>
internal static class FaceRenderer
{
    /// <summary>Most shapes one eye draws (the full-detail eye).</summary>
    internal const int MaxEyeShapes = 6;

    /// <summary>Eye radius, in on-screen pixels, under which the simplified three-shape eye is drawn (#266).</summary>
    internal const float SmallEyeMaxPixels = 4.5f;

    private static readonly ColorRgba s_mouth = new(124, 45, 18, 255);
    private static readonly Vector2 s_faceMiddle = new(0f, -26.0f);
    private static readonly Vector2 s_frontMouth = new(0f, -23.2f);
    private static readonly Vector2 s_profileMouth = new(5.0f, -23.2f);

    /// <summary>Draws the eyes and brows; a head turned north shows none.</summary>
    internal static void Draw(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in BonePose headPose,
        Vector2 origin,
        float sx,
        float sy,
        bool isSouth,
        bool isSide,
        in CharacterPalette palette,
        float hitFlash,
        FaceExpression expression = default)
    {
        // A head turned past an eighth, by its bone or with its figure, is laid out upright and then turned whole.
        Vector2 neck = rig.GetBonePivot(VectorBoneId.Head);
        QuarterTurn turn = QuarterTurn.Nearest(headPose.TiltRadians + (MathF.Sign(sx * sy) * headPose.RotRad), out float leftOver);
        BonePose uprightPose = headPose;
        if (turn.Count != 0)
        {
            (uprightPose.RotRad, uprightPose.TiltRadians) = (0f, leftOver);
        }

        ShapePlacement head = new(neck, in uprightPose, origin, sx, sy);
        ShapePlacement turned = new(neck, in headPose, origin, sx, sy);
        float absS = MathF.Abs(sx);
        int faceStyle = palette.EyeStyle;
        ColorRgba hairMain = palette.Hair;
        ColorRgba irisColor = palette.Iris;
        float eyeH = faceStyle == 2 ? 1.15f : 1.55f;
        float browTilt = faceStyle == 1 ? 0.8f : -0.2f;
        float pixel = OnePixel(batch);
        FaceBrush brush = new(batch, turn, head.Place(s_faceMiddle), turned.Place(s_faceMiddle), pixel);

        // #266: brows in a darkened hair colour, so light hair never merges with the eye whites.
        ColorRgba browCol = HitFlash.Apply(Mix(hairMain, RigInk.Outline, 0.55f), hitFlash);
        if (isSouth)
        {
            Vector2 leftEye = head.Place(new Vector2(-2.5f, -26.0f));
            Vector2 rightEye = head.Place(new Vector2(2.5f, -26.0f));
            float rx = 1.3f * absS;
            float ry = eyeH * absS;
            DrawLidded(in brush, leftEye, rx, ry, 1f, irisColor, hitFlash, pixel, expression.Eyes);
            DrawLidded(in brush, rightEye, rx, ry, -1f, irisColor, hitFlash, pixel, expression.Eyes);
            DrawMouth(in brush, head.Place(s_frontMouth), expression.Mouth, hitFlash, pixel);

            if (IsSmallEye(rx, ry, pixel))
            {
                DrawSmallBrow(in brush, leftEye, rx, ry, browCol, pixel);
                DrawSmallBrow(in brush, rightEye, rx, ry, browCol, pixel);
            }
            else
            {
                Vector2 bl0 = head.Place(new Vector2(-3.8f, -28.0f - browTilt));
                Vector2 bl1 = head.Place(new Vector2(-1.2f, -27.8f + browTilt));
                Vector2 br0 = head.Place(new Vector2(1.2f, -27.8f + browTilt));
                Vector2 br1 = head.Place(new Vector2(3.8f, -28.0f - browTilt));
                brush.Line(bl0, bl1, browCol, MathF.Max(1f, 0.95f * absS));
                brush.Line(br0, br1, browCol, MathF.Max(1f, 0.95f * absS));
            }
        }
        else if (isSide)
        {
            Vector2 eye = head.Place(new Vector2(3.5f, -26.0f));
            float rx = 1.15f * absS;
            float ry = eyeH * absS;
            DrawLidded(in brush, eye, rx, ry, MathF.Sign(sx), irisColor, hitFlash, pixel, expression.Eyes);
            DrawMouth(in brush, head.Place(s_profileMouth), expression.Mouth, hitFlash, pixel);
            if (IsSmallEye(rx, ry, pixel))
            {
                DrawSmallBrow(in brush, eye, rx, ry, browCol, pixel);
            }
        }
    }

    /// <summary>
    /// Builds one eye as a list of shapes (#266). Under <see cref="SmallEyeMaxPixels"/> on-screen pixels the eye is at
    /// most three pixel-snapped rectangles (white, dark pupil toward <paramref name="lookX"/>, one specular pixel), so
    /// idle and walk frames read the same instead of as speckle; larger eyes keep the full lash, iris and highlight detail.
    /// </summary>
    /// <param name="shapes">Destination; at least <see cref="MaxEyeShapes"/> long.</param>
    /// <param name="center">Eye centre in batch units.</param>
    /// <param name="rx">Horizontal radius in batch units.</param>
    /// <param name="ry">Vertical radius in batch units.</param>
    /// <param name="lookX">Side the pupil sits on: +1 right, -1 left (toward the face centre, or the facing side).</param>
    /// <param name="iris">Iris colour.</param>
    /// <param name="hitFlash">Hit flash amount.</param>
    /// <param name="pixel">Size of one on-screen (or low-res) pixel in batch units.</param>
    /// <returns>The number of shapes written.</returns>
    internal static int BuildEye(Span<EyeShape> shapes, Vector2 center, float rx, float ry, float lookX, ColorRgba iris, float hitFlash, float pixel)
    {
        ColorRgba lashCol = HitFlash.Apply(RigInk.Outline, hitFlash * 0.45f);
        if (IsSmallEye(rx, ry, pixel))
        {
            int w = Math.Max(2, (int)MathF.Round(2f * rx / pixel));
            int h = Math.Max(2, (int)MathF.Round(2f * ry / pixel));
            float left = Snap(center.X - (w * pixel * 0.5f), pixel);
            float top = Snap(center.Y - (h * pixel * 0.5f), pixel);
            // Wide eyes centre the pupil between white columns; narrow ones push it toward lookX.
            int pw = w >= 4 ? w - 2 : w - 1;
            float pupilLeft = w >= 4 ? left + pixel : (lookX >= 0f ? left + pixel : left);
            shapes[0] = EyeShape.Rect(new Vector2(left, top), new Vector2(w * pixel, h * pixel), HitFlash.Apply(new ColorRgba(248, 250, 252, 255), hitFlash));
            shapes[1] = EyeShape.Rect(new Vector2(pupilLeft, top), new Vector2(pw * pixel, h * pixel), HitFlash.Apply(Mix(iris, RigInk.Outline, 0.45f), hitFlash));
            if (pw < 2 || h < 3)
            {
                return 2;
            }

            // One catch-light pixel, top-left of the pupil on both eyes (one light direction).
            shapes[2] = EyeShape.Rect(new Vector2(pupilLeft, top), new Vector2(pixel, pixel), ColorRgba.White);
            return 3;
        }

        float r = MathF.Max(rx, ry);
        shapes[0] = EyeShape.Circle(center, r * 1.05f, lashCol);
        shapes[1] = EyeShape.Circle(center, r * 0.88f, HitFlash.Apply(new ColorRgba(248, 250, 252, 255), hitFlash));
        shapes[2] = EyeShape.Circle(center + new Vector2(0f, r * 0.06f), r * 0.62f, HitFlash.Apply(iris, hitFlash));
        shapes[3] = EyeShape.Circle(center + new Vector2(0f, r * 0.08f), r * 0.28f, lashCol);
        shapes[4] = EyeShape.Line(center + new Vector2(-r * 1.15f, -r * 0.78f), center + new Vector2(r * 1.15f, -r * 0.78f), MathF.Max(1.0f, r * 0.36f), lashCol);
        shapes[5] = EyeShape.Circle(center + new Vector2(-r * 0.26f, -r * 0.28f), MathF.Max(0.75f, r * 0.24f), ColorRgba.White);
        return MaxEyeShapes;
    }

    /// <summary>Gets whether an eye of these radii draws the simplified small eye at this pixel size.</summary>
    internal static bool IsSmallEye(float rx, float ry, float pixel) => MathF.Max(rx, ry) / pixel < SmallEyeMaxPixels;

    // One on-screen pixel in batch units: pixel-art mode sets the batch minimum line width to one low-res pixel.
    private static float OnePixel(GeometryBatch batch) => batch.MinLineThickness > 0f ? batch.MinLineThickness : 1f;

    private static void DrawEye(in FaceBrush brush, Vector2 center, float rx, float ry, float lookX, ColorRgba iris, float hitFlash, float pixel)
    {
        Span<EyeShape> shapes = stackalloc EyeShape[MaxEyeShapes];
        int count = BuildEye(shapes, center, rx, ry, lookX, iris, hitFlash, pixel);

        // A small eye is pixels, moved as one block off the grid to where the eye is: by the first of them, its white.
        Vector2 sprite = shapes[0].Kind == EyeShapeKind.Rect ? shapes[0].A - (center - (shapes[0].B * 0.5f)) : default;
        for (int i = 0; i < count; i++)
        {
            ref readonly EyeShape e = ref shapes[i];
            switch (e.Kind)
            {
                case EyeShapeKind.Rect:
                    brush.Laid(e.A, e.B, sprite, e.Color);
                    break;
                case EyeShapeKind.Circle:
                    brush.Circle(e.A, e.Size, e.Color);
                    break;
                case EyeShapeKind.Line:
                default:
                    brush.Line(e.A, e.B, e.Color, e.Size);
                    break;
            }
        }
    }

    // Shut and squinting eyes are a dark line two pixels wide; half-shut ones keep their lower half under a lid.
    private static void DrawLidded(in FaceBrush brush, Vector2 eye, float rx, float ry, float lookX, ColorRgba iris, float hitFlash, float pixel, EyeState state)
    {
        ColorRgba lid = HitFlash.Apply(RigInk.Outline, hitFlash * 0.45f);
        float width = MathF.Max(2f, MathF.Round(2f * rx / pixel)) * pixel;
        float left = eye.X - (width * 0.5f);
        if (state is EyeState.Closed or EyeState.Squint)
        {
            brush.Rectangle(new Vector2(left, eye.Y - (pixel * 0.5f)), new Vector2(width, pixel), lid);
            return;
        }

        DrawEye(in brush, eye, rx, ry, lookX, iris, hitFlash, pixel);
        if (state == EyeState.Half)
        {
            float height = MathF.Max(2f, MathF.Round(2f * ry / pixel)) * pixel;
            brush.Rectangle(new Vector2(left, eye.Y - (height * 0.5f)), new Vector2(width, MathF.Max(pixel, height * 0.5f)), lid);
        }
    }

    // Hurt is a 2x2 pixel mouth; a bite alternates between that and 2x1.
    private static void DrawMouth(in FaceBrush brush, Vector2 at, MouthState state, float hitFlash, float pixel)
    {
        if (state == MouthState.Rest)
        {
            return;
        }

        float height = state == MouthState.ChewShut ? pixel : 2f * pixel;
        brush.Rectangle(at - new Vector2(pixel), new Vector2(2f * pixel, height), HitFlash.Apply(s_mouth, hitFlash));
    }

    // One flat row, one pixel above the eye white, a pixel wider on the outer side.
    private static void DrawSmallBrow(in FaceBrush brush, Vector2 eye, float rx, float ry, ColorRgba color, float pixel)
    {
        int w = Math.Max(2, (int)MathF.Round(2f * rx / pixel));
        int h = Math.Max(2, (int)MathF.Round(2f * ry / pixel));
        float left = eye.X - (w * pixel * 0.5f);
        float top = eye.Y - (h * pixel * 0.5f);
        brush.Rectangle(new Vector2(left, top - (2f * pixel)), new Vector2(w * pixel, pixel), color);
    }

    private static float Snap(float v, float pixel) => MathF.Round(v / pixel) * pixel;

    private static Vector2 Snap(Vector2 v, float pixel) => new(Snap(v.X, pixel), Snap(v.Y, pixel));

    private static ColorRgba Mix(ColorRgba a, ColorRgba b, float t) => new(
        (byte)(a.R + ((b.R - a.R) * t)),
        (byte)(a.G + ((b.G - a.G) * t)),
        (byte)(a.B + ((b.B - a.B) * t)),
        a.A);
}
