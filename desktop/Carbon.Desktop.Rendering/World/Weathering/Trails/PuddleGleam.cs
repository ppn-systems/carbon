// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Weathering.Trails;

/// <summary>
/// The light a puddle gives back after dark: a run of the colour of the nearest light that reaches it, paler than the
/// light and weaker the further it is, on the side toward it; or else a pale one from the moon, high on the left where
/// the light of this world comes from.
/// </summary>
internal static class PuddleGleam
{
    private const float Cell = PuddleSpot.Cell;
    private const float Dark = 0.35f;

    // How far the light's own colour is turned toward white on the water, and how much of it is left at the edge of its reach.
    private const float Pale = 0.3f;
    private const float Strong = 235f;
    private const float AtTheEdge = 0.35f;

    private static readonly ColorRgba s_moon = new(0xEA, 0xF2, 0xFF, 255);

    public static void Draw(
        GeometryBatch batch, in PuddleSpot spot, PuddleShape shape, ReadOnlySpan<PointLight> lights, float night)
    {
        ArgumentNullException.ThrowIfNull(shape);
        if (night <= Dark)
        {
            return;
        }

        int length = Math.Max(6, spot.Columns / 2);
        if (TryFindLamp(lights, spot.Middle, out PointLight lamp, out float away))
        {
            ColorRgba given = Given(lamp.Color, away);
            int side = Math.Sign(lamp.Position.X - spot.Middle.X);
            int column = (spot.Columns / 2) + (side * (spot.Columns / 5));
            Run(batch, in spot, shape, column - (length / 2), length, shape.Rows / 2, given);
            Run(batch, in spot, shape, column - (length / 4), length / 2, (shape.Rows / 2) + 3, given.WithAlphaFactor(0.7f));
        }
        else
        {
            float shows = Math.Min(1f, (night - Dark) * 3f);
            int row = shape.Rows / 3;
            Run(batch, in spot, shape, spot.Columns / 6, length, row, s_moon.WithAlphaFactor(shows));
            Run(batch, in spot, shape, (spot.Columns / 5) + 2, length / 2, row + 3, s_moon.WithAlphaFactor(shows * 0.6f));
        }
    }

    // The nearest light that reaches the water, and how far into its reach the water lies, 0..1.
    private static bool TryFindLamp(ReadOnlySpan<PointLight> lights, Vector2 water, out PointLight lamp, out float away)
    {
        lamp = default;
        away = 1f;
        float nearest = float.MaxValue;
        foreach (ref readonly PointLight light in lights)
        {
            float distance = Vector2.DistanceSquared(light.Position, water);
            if (distance < light.Radius * light.Radius && distance < nearest)
            {
                (nearest, lamp) = (distance, light);
                away = MathF.Sqrt(distance) / light.Radius;
            }
        }

        return nearest < float.MaxValue;
    }

    private static ColorRgba Given(ColorRgba light, float away) => new(
        Toward(light.R), Toward(light.G), Toward(light.B), (byte)(Strong * float.Lerp(1f, AtTheEdge, away)));

    private static byte Toward(byte channel) => (byte)(channel + ((255 - channel) * Pale));

    private static void Run(
        GeometryBatch batch, in PuddleSpot spot, PuddleShape shape, int from, int length, int row, ColorRgba color)
    {
        ulong bits = (1UL << length) - 1UL;
        bits = from >= 0 ? bits << from : bits >> -from;
        bits &= shape.Row(row);
        while (PuddleShape.TryTakeRun(ref bits, out int start, out int end))
        {
            batch.FillRectangle(
                new RectangleF(spot.Corner.X + (start * Cell), spot.Corner.Y + (row * Cell), (end - start) * Cell, Cell), color);
        }
    }
}
