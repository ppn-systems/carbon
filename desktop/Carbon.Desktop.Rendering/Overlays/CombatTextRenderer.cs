// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>Floating combat numbers over the world, and the star behind a critical hit.</summary>
internal static class CombatTextRenderer
{
    private const int StarRays = 6;
    private const float StarHalfWidth = 1.5f;

    // The star is wider than tall, like the number in front of it.
    private const float StarStretch = 1.25f;

    public static void DrawGeometry(GeometryBatch batch, CombatTextFeed feed, CameraRig2D cameraRig, ImpactFeelOptions feel, bool staticShapes = false)
    {
        if (feel.ReduceFlashes)
        {
            return;
        }

        for (int i = 0; i < CombatTextFeed.Capacity; i++)
        {
            ref readonly FloatingCombatText text = ref feed.FromOldest(i);
            if (text.Kind != CombatTextKind.Crit || text.Age >= CombatTextMotion.StarSeconds)
            {
                continue;
            }

            Vector2 centre = CentreOf(in text, cameraRig, feel.ReduceMotion, width: 0f);
            float radius = CombatTextMotion.StarRadius(text.Age, staticShapes || feel.ReduceMotion);
            float alpha = CombatTextMotion.StarAlpha(text.Age);
            DrawStar(batch, centre, radius + 1f, StarHalfWidth + 1f, new ColorRgba(10, 12, 18, (byte)(alpha * 190f)));
            DrawStar(batch, centre, radius, StarHalfWidth, new ColorRgba(255, 233, 160, (byte)(alpha * 255f)));
        }
    }

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, CombatTextFeed feed, CameraRig2D cameraRig, ImpactFeelOptions feel)
    {
        for (int i = 0; i < CombatTextFeed.Capacity; i++)
        {
            ref readonly FloatingCombatText text = ref feed.FromOldest(i);
            if (!CombatTextFeed.IsAlive(in text))
            {
                continue;
            }

            byte alpha = (byte)(CombatTextMotion.Alpha(text.Age) * 255f);
            float scale = CombatTextMotion.Scale(text.Kind, text.Age, feel.ReduceMotion);
            RectangleF box = BoxOf(in text, font, cameraRig, feel.ReduceMotion);
            Vector2 pos = new(box.X, box.Y);
            spriteBatch.DrawOutlinedString(
                font,
                text.Text,
                pos,
                new ColorRgba(text.Color.R, text.Color.G, text.Color.B, alpha),
                // Eight outline copies overlap: they fade faster, or a fading number turns into a dark blot.
                new ColorRgba(10, 12, 18, (byte)(alpha * alpha / 255)),
                1,
                scale);
        }
    }

    /// <summary>
    /// Gets where a number is drawn on screen. Damage the hero takes stands beside their head, on the side it drifts to,
    /// so it never covers their face.
    /// </summary>
    internal static RectangleF BoxOf(in FloatingCombatText text, BitmapFont font, CameraRig2D cameraRig, bool reduceMotion)
    {
        float scale = CombatTextMotion.Scale(text.Kind, text.Age, reduceMotion);
        TextMeasureOutcome size = font.MeasureString(text.Text, TextLayoutOptions.Default, scale);
        Vector2 centre = CentreOf(in text, cameraRig, reduceMotion, size.Width);
        float top = centre.Y - (size.Height * 0.5f);
        if (text.Lift < 0f)
        {
            // A number over another pops upwards only: it keeps the foot it settles with.
            float settled = font.MeasureString(text.Text, TextLayoutOptions.Default, CombatTextMotion.Scale(text.Kind, text.Age, reduceMotion: true)).Height;
            top = centre.Y + (settled * 0.5f) - size.Height;
        }

        return new RectangleF(MathF.Floor(centre.X - (size.Width * 0.5f)), MathF.Floor(top), size.Width, size.Height);
    }

    private static Vector2 CentreOf(in FloatingCombatText text, CameraRig2D cameraRig, bool reduceMotion, float width)
    {
        Vector2 world = text.Position;
        Vector2 screen = cameraRig.Camera.WorldToScreen(in world) + new Vector2(0f, text.Lift) +
            CombatTextMotion.Offset(text.Kind, text.Age, text.Side, reduceMotion);
        if (text.Kind == CombatTextKind.Taken)
        {
            screen.X += text.Side * ((HeroOutline.HalfWidth * cameraRig.Camera.Zoom) + (width * 0.5f));
        }

        return new Vector2(MathF.Floor(screen.X), MathF.Floor(screen.Y));
    }

    // Six bars from the middle out, wider than tall so their tips stand clear of the number.
    private static void DrawStar(GeometryBatch batch, Vector2 centre, float radius, float halfWidth, ColorRgba color)
    {
        Span<Vector2> bar = stackalloc Vector2[4];
        for (int ray = 0; ray < StarRays; ray++)
        {
            (float sin, float cos) = MathF.SinCos((ray + 0.5f) * (MathF.Tau / StarRays));
            Vector2 reach = new(cos * radius * StarStretch, sin * radius);
            Vector2 across = Vector2.Normalize(new Vector2(-reach.Y, reach.X)) * halfWidth;
            Vector2 tip = centre + reach;
            bar[0] = centre - across;
            bar[1] = tip - across;
            bar[2] = tip + across;
            bar[3] = centre + across;
            batch.FillConvexPolygon(bar, color);
        }
    }
}
