// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Desktop.Rendering.World.Shots.Shapes;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>Paints one shot in flight, on whole art pixels.</summary>
internal static class ShotPainter
{
    /// <summary>Gets how far above its place on the ground a shot flies.</summary>
    public static readonly Vector2 Height = new(0f, -8f);

    /// <summary>Paints <paramref name="kind"/> at <paramref name="at"/> flying along <paramref name="velocity"/>.</summary>
    public static void Paint(ref PixelSurface surface, Vector2 at, Vector2 velocity, ShotKind kind, bool second, bool hostile, in ShotSettings settings)
    {
        ArgumentNullException.ThrowIfNull(kind);
        int way = velocity.LengthSquared() > 1e-4f ? ShotSprite.WayOf(velocity.X, velocity.Y) : 0;
        ShotSprite sprite = kind.Picture(second, hostile);
        (int X, int Y) centre = ((int)MathF.Round(at.X / surface.Cell), (int)MathF.Round(at.Y / surface.Cell));
        // A plain shot's tail is its dark rim: its wood is lost on sand and its white on snow.
        ElementInks inks = ElementInks.Of(kind.Element);
        ColorRgba trail = kind.Element == Element.Plain ? inks.Rim : inks.Middle;
        ShotTail.Paint(ref surface, centre, way, sprite.TailStart(way), trail, kind.Size, hostile, settings.Low || surface.IsLow);
        foreach (ShotCell cell in sprite.Cells(way))
        {
            surface.Fill(centre.X + cell.X, centre.Y + cell.Y, cell.Width, cell.Height, ShotPalette.Of(cell.Ink, kind.Element));
        }
    }
}
