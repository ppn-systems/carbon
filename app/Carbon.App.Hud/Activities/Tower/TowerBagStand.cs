// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Hud.Activities.Tower;

/// <summary>The lit plinth a bag of the tower stands on, and the slow breath of the bag itself.</summary>
internal static class TowerBagStand
{
    private const float PlinthH = 14f;
    private const float Breath = 0.035f;
    private const float BreathSpeed = 1.8f;

    private static readonly ColorRgba s_stone = new(71, 85, 105);
    private static readonly ColorRgba s_top = new(148, 163, 184);

    /// <summary>Gets <paramref name="picture"/> as it stands at <paramref name="time"/>: still at time 0, so reduced motion holds it.</summary>
    public static RectangleF Breathing(in RectangleF picture, float time, int index)
    {
        float grow = picture.Width * Breath * MathF.Sin((time * BreathSpeed) + (index * MathF.PI * 0.5f * MathF.Sign(time)));
        return new RectangleF(picture.X - (grow * 0.5f), picture.Y - grow, picture.Width + grow, picture.Height + grow);
    }

    /// <summary>Draws the light and the plinth under <paramref name="picture"/>; call before the bag is drawn.</summary>
    public static void Draw(GeometryBatch batch, in RectangleF picture, ColorRgba light)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float middle = picture.X + (picture.Width * 0.5f);
        float top = picture.Bottom - 8f;
        batch.FillRadialGradient(picture.Center, picture.Width * 0.72f, new ColorRgba(light.R, light.G, light.B, 80), new ColorRgba(light.R, light.G, light.B, 0));
        Span<Vector2> stone =
        [
            new(middle - (picture.Width * 0.46f), top), new(middle + (picture.Width * 0.46f), top),
            new(middle + (picture.Width * 0.56f), top + PlinthH), new(middle - (picture.Width * 0.56f), top + PlinthH),
        ];
        batch.FillConvexPolygon(stone, s_stone);
        batch.FillRectangle(new RectangleF(middle - (picture.Width * 0.46f), top, picture.Width * 0.92f, 3f), s_top);
        batch.FillRadialGradient(new Vector2(middle, top + 1f), picture.Width * 0.4f, new ColorRgba(light.R, light.G, light.B, 150), new ColorRgba(light.R, light.G, light.B, 0), scaleY: 0.22f);
    }
}
