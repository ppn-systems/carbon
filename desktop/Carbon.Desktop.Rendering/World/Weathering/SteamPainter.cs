// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Weathering.Trails;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// The steam the sun lifts off wet ground: in the first 90 s it stands on it, at most 8 wisps rise from the puddles of
/// the view, broken rows of cells that last 3 s and drift with the wind.
/// </summary>
internal static class SteamPainter
{
    public const int Most = 8;

    public const float LiftsFor = 90f;

    private const float Lasts = 3f;
    private const float Cell = PuddleSpot.Cell;
    private const float MostAlpha = 40f;
    private const float Rise = 24f;

    private static readonly ColorRgba s_steam = new(0xF0, 0xF5, 0xFF, 255);

    public static void Draw(
        GeometryBatch batch, PuddleLayer puddles, float tileSize, in RectangleF view, float sunOnWet, float time, in WindField wind, bool still)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(puddles);
        if (sunOnWet <= 0f || sunOnWet >= LiftsFor)
        {
            return;
        }

        // It thins out toward the end of its time.
        float strength = MathF.Min(1f, (LiftsFor - sunOnWet) / 20f);
        float side = PuddlePlaces.SquareTiles * tileSize;
        int lastX = (int)MathF.Floor((view.X + view.Width) / side);
        int lastY = (int)MathF.Floor((view.Y + view.Height) / side);
        int shown = 0;
        for (int sy = (int)MathF.Floor(view.Y / side); sy <= lastY && shown < Most; sy++)
        {
            for (int sx = (int)MathF.Floor(view.X / side); sx <= lastX && shown < Most; sx++)
            {
                if (puddles.TryGetSquare(sx, sy, out PuddleSpot spot))
                {
                    shown++;
                    Wisp(batch, in spot, time, strength, in wind, still);
                }
            }
        }
    }

    private static void Wisp(GeometryBatch batch, in PuddleSpot spot, float time, float strength, in WindField wind, bool still)
    {
        float turns = (time / Lasts) + ((spot.Seed & 0xFF) / 256f);
        float spent = turns - MathF.Floor(turns);
        float alpha = MostAlpha * strength * MathF.Sin(MathF.PI * spent);
        Vector2 at = spot.Middle;
        if (!still)
        {
            at += new Vector2(wind.Carried(14f / Lasts, spent * Lasts), -Rise * spent);
        }

        Vector2 origin = WildPixels.Snap(at, Cell);
        ColorRgba color = s_steam with { A = (byte)alpha };
        for (int row = 0; row < 3; row++)
        {
            int lean = (int)MathF.Round(MathF.Sin((row * 1.7f) + (spent * 5f)) * 2f);
            WildPixels.Block(batch, origin, lean - 3, -3 * row, 4, 1, color, Cell);
            WildPixels.Block(batch, origin, lean + 3, (-3 * row) - 1, 2, 1, color, Cell);
        }
    }
}
