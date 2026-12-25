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
        Vector2 headPivot = rig.GetBonePivot(VectorBoneId.Head);
        float absS = MathF.Abs(sx);
        int faceStyle = palette.EyeStyle;
        ColorRgba hairMain = palette.Hair;
        ColorRgba irisColor = palette.Iris;
        float eyeH = faceStyle == 2 ? 1.15f : 1.55f;
        float browTilt = faceStyle == 1 ? 0.8f : -0.2f;
        float pixel = OnePixel(batch);

        // #266: brows in a darkened hair colour, so light hair never merges with the eye whites.
        ColorRgba browCol = HitFlash.Apply(Mix(hairMain, RigSpace.Outline, 0.55f), hitFlash);
        if (isSouth)
        {
            Vector2 leftEye = RigSpace.Transform(new Vector2(-2.5f, -26.0f), headPivot, headPose, origin, sx, sy);
            Vector2 rightEye = RigSpace.Transform(new Vector2(2.5f, -26.0f), headPivot, headPose, origin, sx, sy);
            float rx = 1.3f * absS;
            float ry = eyeH * absS;
            DrawLidded(batch, leftEye, rx, ry, 1f, irisColor, hitFlash, pixel, expression.Eyes);
            DrawLidded(batch, rightEye, rx, ry, -1f, irisColor, hitFlash, pixel, expression.Eyes);
            DrawMouth(batch, RigSpace.Transform(s_frontMouth, headPivot, headPose, origin, sx, sy), expression.Mouth, hitFlash, pixel);

            if (IsSmallEye(rx, ry, pixel))
            {
                DrawSmallBrow(batch, leftEye, rx, ry, browCol, pixel);
                DrawSmallBrow(batch, rightEye, rx, ry, browCol, pixel);
            }
            else
            {
                Vector2 bl0 = RigSpace.Transform(new Vector2(-3.8f, -28.0f - browTilt), headPivot, headPose, origin, sx, sy);
                Vector2 bl1 = RigSpace.Transform(new Vector2(-1.2f, -27.8f + browTilt), headPivot, headPose, origin, sx, sy);
                Vector2 br0 = RigSpace.Transform(new Vector2(1.2f, -27.8f + browTilt), headPivot, headPose, origin, sx, sy);
                Vector2 br1 = RigSpace.Transform(new Vector2(3.8f, -28.0f - browTilt), headPivot, headPose, origin, sx, sy);
                batch.DrawLine(bl0, bl1, browCol, MathF.Max(1f, 0.95f * absS));
                batch.DrawLine(br0, br1, browCol, MathF.Max(1f, 0.95f * absS));
            }
        }
        else if (isSide)
        {
            Vector2 eye = RigSpace.Transform(new Vector2(3.5f, -26.0f), headPivot, headPose, origin, sx, sy);
            float rx = 1.15f * absS;
            float ry = eyeH * absS;
            DrawLidded(batch, eye, rx, ry, MathF.Sign(sx), irisColor, hitFlash, pixel, expression.Eyes);
            DrawMouth(batch, RigSpace.Transform(s_profileMouth, headPivot, headPose, origin, sx, sy), expression.Mouth, hitFlash, pixel);
            if (IsSmallEye(rx, ry, pixel))
            {
                DrawSmallBrow(batch, eye, rx, ry, browCol, pixel);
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
        ColorRgba lashCol = HitFlash.Apply(RigSpace.Outline, hitFlash * 0.45f);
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
            shapes[1] = EyeShape.Rect(new Vector2(pupilLeft, top), new Vector2(pw * pixel, h * pixel), HitFlash.Apply(Mix(iris, RigSpace.Outline, 0.45f), hitFlash));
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

    private static void DrawEye(GeometryBatch batch, Vector2 center, float rx, float ry, float lookX, ColorRgba iris, float hitFlash, float pixel)
    {
        Span<EyeShape> shapes = stackalloc EyeShape[MaxEyeShapes];
        int count = BuildEye(shapes, center, rx, ry, lookX, iris, hitFlash, pixel);
        for (int i = 0; i < count; i++)
        {
            ref readonly EyeShape e = ref shapes[i];
            switch (e.Kind)
            {
                case EyeShapeKind.Rect:
                    batch.FillRectangle(new RectangleF(e.A.X, e.A.Y, e.B.X, e.B.Y), e.Color);
                    break;
                case EyeShapeKind.Circle:
                    batch.FillCircle(e.A, e.Size, e.Color, 10);
                    break;
                case EyeShapeKind.Line:
                default:
                    batch.DrawLine(e.A, e.B, e.Color, e.Size);
                    break;
            }
        }
    }

    // Shut and squinting eyes are a dark line two pixels wide; half-shut ones keep their lower half under a lid.
    private static void DrawLidded(GeometryBatch batch, Vector2 eye, float rx, float ry, float lookX, ColorRgba iris, float hitFlash, float pixel, EyeState state)
    {
        ColorRgba lid = HitFlash.Apply(RigSpace.Outline, hitFlash * 0.45f);
        float width = MathF.Max(2f, MathF.Round(2f * rx / pixel)) * pixel;
        float left = Snap(eye.X - (width * 0.5f), pixel);
        if (state is EyeState.Closed or EyeState.Squint)
        {
            batch.FillRectangle(new RectangleF(left, Snap(eye.Y - (pixel * 0.5f), pixel), width, pixel), lid);
            return;
        }

        DrawEye(batch, eye, rx, ry, lookX, iris, hitFlash, pixel);
        if (state == EyeState.Half)
        {
            float height = MathF.Max(2f, MathF.Round(2f * ry / pixel)) * pixel;
            batch.FillRectangle(new RectangleF(left, Snap(eye.Y - (height * 0.5f), pixel), width, MathF.Max(pixel, height * 0.5f)), lid);
        }
    }

    // Hurt is a 2x2 pixel mouth; a bite alternates between that and 2x1.
    private static void DrawMouth(GeometryBatch batch, Vector2 at, MouthState state, float hitFlash, float pixel)
    {
        if (state == MouthState.Rest)
        {
            return;
        }

        float height = state == MouthState.ChewShut ? pixel : 2f * pixel;
        batch.FillRectangle(new RectangleF(Snap(at.X - pixel, pixel), Snap(at.Y - pixel, pixel), 2f * pixel, height), HitFlash.Apply(s_mouth, hitFlash));
    }

    // One flat row, one pixel above the eye white, a pixel wider on the outer side.
    private static void DrawSmallBrow(GeometryBatch batch, Vector2 eye, float rx, float ry, ColorRgba color, float pixel)
    {
        int w = Math.Max(2, (int)MathF.Round(2f * rx / pixel));
        int h = Math.Max(2, (int)MathF.Round(2f * ry / pixel));
        float left = Snap(eye.X - (w * pixel * 0.5f), pixel);
        float top = Snap(eye.Y - (h * pixel * 0.5f), pixel);
        batch.FillRectangle(new RectangleF(left, top - (2f * pixel), w * pixel, pixel), color);
    }

    private static float Snap(float v, float pixel) => MathF.Round(v / pixel) * pixel;

    private static ColorRgba Mix(ColorRgba a, ColorRgba b, float t) => new(
        (byte)(a.R + ((b.R - a.R) * t)),
        (byte)(a.G + ((b.G - a.G) * t)),
        (byte)(a.B + ((b.B - a.B) * t)),
        a.A);
}
