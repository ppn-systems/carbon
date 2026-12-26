// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// A circle, or the part of one a cone covers: the two shapes a blow can reach (the server tests circles, not
/// ellipses), drawn in whole art pixels. A dashed edge drifts toward its far end.
/// </summary>
internal readonly record struct TelegraphArea(Vector2 Centre, float Radius, float From, float Sweep)
{
    private bool IsCircle => this.Sweep >= MathF.Tau;

    public static TelegraphArea Circle(Vector2 centre, float radius) => new(centre, radius, 0f, MathF.Tau);

    public static TelegraphArea Wedge(Vector2 origin, Vector2 direction, float radius, float halfAngle)
    {
        float half = Math.Clamp(halfAngle, 0.05f, MathF.PI);
        return new TelegraphArea(origin, radius, MathF.Atan2(direction.Y, direction.X) - half, half * 2f);
    }

    /// <summary>Fills the area out to <paramref name="radius"/>, one run of pixels a row (two past a half turn).</summary>
    public void Fill(GeometryBatch batch, float px, float radius, ColorRgba color)
    {
        int first = (int)MathF.Floor((this.Centre.Y - radius) / px);
        int last = (int)MathF.Ceiling((this.Centre.Y + radius) / px);
        for (int row = first; row < last; row++)
        {
            float y = ((row + 0.5f) * px) - this.Centre.Y;
            float square = (radius * radius) - (y * y);
            if (square <= 0f)
            {
                continue;
            }

            float half = MathF.Sqrt(square);
            if (this.IsCircle)
            {
                this.Run(batch, px, row, -half, half, color);
            }
            else if (this.Sweep <= MathF.PI)
            {
                (float low, float high) = Between(this.From, this.From + this.Sweep, y, -half, half);
                this.Run(batch, px, row, low, high, color);
            }
            else
            {
                // Wider than a half turn: the circle without the narrow wedge left out.
                (float low, float high) = Between(this.From + this.Sweep, this.From + MathF.Tau, y, -half, half);
                if (high <= low)
                {
                    this.Run(batch, px, row, -half, half, color);
                }
                else
                {
                    this.Run(batch, px, row, -half, low, color);
                    this.Run(batch, px, row, high, half, color);
                }
            }
        }
    }

    /// <summary>The curved edge at <paramref name="radius"/>, <paramref name="thickness"/> pixels in from it.</summary>
    public void Curve(GeometryBatch batch, float px, float radius, int thickness, ColorRgba color, bool dashed, float drift)
    {
        for (int ring = 0; ring < thickness; ring++)
        {
            float r = radius - ((ring + 0.5f) * px);
            if (r <= px)
            {
                return;
            }

            int steps = (int)MathF.Ceiling(this.Sweep * r / px);
            (int X, int Y) previous = (int.MinValue, int.MinValue);
            for (int i = 0; i < steps; i++)
            {
                float angle = this.From + (this.Sweep * ((i + 0.5f) / steps));
                (float sin, float cos) = MathF.SinCos(angle);
                (int X, int Y) cell = ((int)MathF.Floor((this.Centre.X + (cos * r)) / px), (int)MathF.Floor((this.Centre.Y + (sin * r)) / px));
                if (cell != previous && (!dashed || TelegraphMarks.Dash((angle * radius / px) - drift)))
                {
                    PixelGround.Block(batch, px, cell.X, cell.Y, 1, 1, color);
                }

                previous = cell;
            }
        }
    }

    /// <summary>The two straight sides of a cone.</summary>
    public void Sides(GeometryBatch batch, float px, int thickness, ColorRgba color, bool dashed, float drift)
    {
        if (this.IsCircle)
        {
            return;
        }

        int steps = (int)(this.Radius / px);
        for (int side = 0; side < 2; side++)
        {
            (float sin, float cos) = MathF.SinCos(this.From + (side * this.Sweep));
            Vector2 along = new(cos, sin);
            Vector2 inward = side == 0 ? new Vector2(-sin, cos) : new Vector2(sin, -cos);
            for (int i = 1; i < steps; i++)
            {
                if (dashed && !TelegraphMarks.Dash(i - drift))
                {
                    continue;
                }

                for (int t = 0; t < thickness; t++)
                {
                    Vector2 at = this.Centre + (along * (i * px)) + (inward * ((t + 0.5f) * px));
                    PixelGround.Block(batch, px, (int)MathF.Floor(at.X / px), (int)MathF.Floor(at.Y / px), 1, 1, color);
                }
            }
        }
    }

    // The part of [low, high] on a row that lies between two rays less than a half turn apart.
    private static (float Low, float High) Between(float from, float to, float y, float low, float high)
    {
        (float sinFrom, float cosFrom) = MathF.SinCos(from);
        (float sinTo, float cosTo) = MathF.SinCos(to);
        (low, high) = Clip(-sinFrom, cosFrom * y, low, high);
        return Clip(sinTo, -cosTo * y, low, high);
    }

    // Keeps the x with normal * x + rest >= 0.
    private static (float Low, float High) Clip(float normal, float rest, float low, float high)
    {
        if (normal > 1e-5f)
        {
            return (MathF.Max(low, -rest / normal), high);
        }

        if (normal < -1e-5f)
        {
            return (low, MathF.Min(high, -rest / normal));
        }

        return rest >= 0f ? (low, high) : (0f, 0f);
    }

    private void Run(GeometryBatch batch, float px, int row, float low, float high, ColorRgba color)
    {
        int from = (int)MathF.Round((this.Centre.X + low) / px);
        int to = (int)MathF.Round((this.Centre.X + high) / px);
        if (to > from)
        {
            PixelGround.Block(batch, px, from, row, to - from, 1, color);
        }
    }
}
