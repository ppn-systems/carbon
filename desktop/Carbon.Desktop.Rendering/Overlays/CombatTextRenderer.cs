// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Ui.Fonts;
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

    public static void DrawGeometry(GeometryBatch batch, in OverlayFrame frame)
    {
        if (frame.Feel.ReduceFlashes)
        {
            return;
        }

        CombatTextFeed feed = frame.Feedback.Texts;
        float pixels = frame.Scale.Pixels;
        for (int i = 0; i < CombatTextFeed.Capacity; i++)
        {
            ref readonly FloatingCombatText text = ref feed.FromOldest(i);
            if (text.Kind != CombatTextKind.Crit || text.Age >= CombatTextMotion.StarSeconds)
            {
                continue;
            }

            Vector2 centre = CentreOf(in text, frame.Camera, frame.Scale, frame.Feel.ReduceMotion, width: 0f);
            float radius = CombatTextMotion.StarRadius(text.Age, frame.Plain || frame.Feel.ReduceMotion) * pixels;
            float alpha = CombatTextMotion.StarAlpha(text.Age);
            DrawStar(batch, centre, radius + pixels, (StarHalfWidth + 1f) * pixels, new ColorRgba(10, 12, 18, (byte)(alpha * 190f)));
            DrawStar(batch, centre, radius, StarHalfWidth * pixels, new ColorRgba(255, 233, 160, (byte)(alpha * 255f)));
        }
    }

    /// <summary>
    /// Writes the numbers, size by size: each size has an atlas of its own, so the draw calls do not follow the numbers' ages.
    /// </summary>
    public static void DrawText(SpriteBatch spriteBatch, in OverlayFrame frame)
    {
        CombatTextFeed feed = frame.Feedback.Texts;
        RectangleF catchPlate = frame.CatchPlate.Width > 0f ? frame.OnScreen(frame.CatchPlate) : default;
        for (CombatNumberSize size = CombatNumberSize.Small; size <= CombatNumberSize.Large; size++)
        {
            BitmapFont font = FontOf(size, frame.Fonts, frame.Numbers);
            for (int i = 0; i < CombatTextFeed.Capacity; i++)
            {
                ref readonly FloatingCombatText text = ref feed.FromOldest(i);
                if (!CombatTextFeed.IsAlive(in text) || CombatTextMotion.SizeOf(in text) != size)
                {
                    continue;
                }

                byte alpha = (byte)(CombatTextMotion.Alpha(text.Age) * 255f);
                RectangleF box = BoxOf(in text, font, frame.Camera, frame.Scale, frame.Feel.ReduceMotion);
                if (IsUnderCatch(in text, in box, in catchPlate))
                {
                    continue;
                }

                spriteBatch.DrawOutlinedString(
                    font,
                    text.Text,
                    frame.Scale.Units(box.X, box.Y),
                    new ColorRgba(text.Color.R, text.Color.G, text.Color.B, alpha),
                    new ColorRgba(10, 12, 18, alpha),
                    CombatTextMotion.Scale(text.Age, frame.Feel.ReduceMotion));
            }
        }
    }

    /// <summary>
    /// Gets whether <paramref name="text"/> gives way to the plate over a catch held up: news of nobody's body, such as
    /// the gain of the fish the plate names, is not written across it. The toast still says it.
    /// </summary>
    internal static bool IsUnderCatch(in FloatingCombatText text, in RectangleF box, in RectangleF catchPlate) =>
        catchPlate.Width > 0f && text.TargetNetworkId == 0UL && !text.OnHero &&
        box.X < catchPlate.Right && box.Right > catchPlate.X && box.Y < catchPlate.Bottom && box.Bottom > catchPlate.Y;

    /// <summary>Gets the face of a size.</summary>
    public static BitmapFont FontOf(CombatNumberSize size, GameFontSet fonts, NumberFontSet? numbers) => size switch
    {
        CombatNumberSize.Medium => numbers?.Medium ?? fonts.Numeric,
        CombatNumberSize.Large => numbers?.Large ?? fonts.Numeric,
        CombatNumberSize.Small or _ => fonts.Numeric,
    };

    /// <summary>
    /// Gets where a number is drawn on screen, in pixels. Damage the hero takes stands beside their head, on the side it
    /// drifts to, so it never covers their face.
    /// </summary>
    internal static RectangleF BoxOf(in FloatingCombatText text, BitmapFont font, CameraRig2D cameraRig, OverlayScale scale, bool reduceMotion)
    {
        float pop = CombatTextMotion.Scale(text.Age, reduceMotion);
        TextMeasureOutcome size = font.MeasureString(text.Text, TextLayoutOptions.Default, pop);
        float width = size.Width * scale.Pixels;
        float height = size.Height * scale.Pixels;
        Vector2 centre = CentreOf(in text, cameraRig, scale, reduceMotion, width);
        float top = centre.Y - (height * 0.5f);
        if (text.Lift < 0f || text.Stand == NumberStand.Over)
        {
            // A number over another, or over a plate, pops upwards only: it keeps the foot it settles with.
            float settled = font.MeasureString(text.Text, TextLayoutOptions.Default, 1f).Height * scale.Pixels;
            top = centre.Y + (settled * 0.5f) - height;
        }

        return new RectangleF(MathF.Floor(centre.X - (width * 0.5f)), MathF.Floor(top), width, height);
    }

    private static Vector2 CentreOf(in FloatingCombatText text, CameraRig2D cameraRig, OverlayScale scale, bool reduceMotion, float width)
    {
        Vector2 world = text.Position;
        Vector2 screen = cameraRig.Camera.WorldToScreen(in world) +
            ((new Vector2(0f, text.Lift) + CombatTextMotion.Offset(text.Kind, text.Age, text.Side, reduceMotion)) * scale.Pixels);
        if (text.Stand == NumberStand.Beside)
        {
            screen.X += text.Side * width * 0.5f;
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
