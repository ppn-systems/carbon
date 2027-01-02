// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Painting;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;

namespace Carbon.App.Rendering.World.Props;

/// <summary>
/// A cracked wall in the stone of its mine, with the dust a draught drives out of its great crack (ADR-228 D11): the dust
/// is what tells, in the dark, that there is air behind it.
/// </summary>
internal static class CrackedWallPainter
{
    private const int Motes = 14;
    private const float CellUnits = 2f;

    // A mote crosses from the crack to the floor before it in about three seconds.
    private const float Pace = 0.34f;

    /// <summary>Draws a standing wall and its dust.</summary>
    public static void Draw(
        GeometryBatch batch, in MapProp prop, IVectorArtLibrary? art, MineKind mine, float time, bool still,
        Vector2 shakeOffset = default, float hitFlash = 0f)
    {
        if (art is null || !art.TryGetProp((byte)MapPropKind.CrackedWall, out CompiledPropArt? wall))
        {
            return;
        }

        CompiledVectorShape[][] palettes = wall.GroundBodies[0];
        float size = prop.Radius / wall.DesignRadius;
        Vector2 origin = prop.WorldPosition + shakeOffset;

        // Every other tile is mirrored, so that a wall two wide has two cracks and not one crack twice.
        bool mirrored = ((int)MathF.Floor(prop.WorldPositionX / (prop.Radius * 2f)) & 1) != 0;
        ShapeListPainter.Draw(batch, palettes[(int)mine % palettes.Length], origin, mirrored ? -size : size, size, hitFlash);
        Draught(batch, prop.WorldPosition, size, still ? 0f : time);
    }

    /// <summary>Draws the rubble of a wall brought down.</summary>
    public static void DrawRemnant(GeometryBatch batch, in MapProp prop, IVectorArtLibrary? art, MineKind mine)
    {
        if (art is null || !art.TryGetProp((byte)MapPropKind.CrackedWall, out CompiledPropArt? wall) || wall.RemnantVariants.Length == 0)
        {
            return;
        }

        float size = prop.Radius / wall.DesignRadius;
        ShapeListPainter.Draw(batch, wall.RemnantVariants[(int)mine % wall.RemnantVariants.Length], prop.WorldPosition, size, size, 0f);
    }

    // Each mote leaves the foot of the crack, drifts out and aside and thins away; where it is follows from the time alone.
    private static void Draught(GeometryBatch batch, Vector2 foot, float size, float time)
    {
        float pixel = batch.MinLineThickness;
        float cell = pixel > 0f ? MathF.Max(1f, MathF.Round(CellUnits / pixel)) * pixel : CellUnits;
        float seed = ((foot.X * 0.013f) + (foot.Y * 0.029f)) % 1f;
        for (int i = 0; i < Motes; i++)
        {
            float age = ((time * Pace) + (i / (float)Motes) + seed) % 1f;
            float aside = MathF.Sin((i * 2.4f) + (age * 4f)) * (2f + (age * 14f));
            Vector2 at = foot + (new Vector2(aside, 2f + (age * 24f) - (MathF.Sin(age * MathF.PI) * (i % 3) * 5f)) * size);
            float fade = MathF.Min(1f, age * 6f) * (1f - age);
            float side = i % 3 == 0 ? cell * 3f : cell * 2f;
            batch.FillRectangle(
                new RectangleF(MathF.Floor(at.X / cell) * cell, MathF.Floor(at.Y / cell) * cell, side, side),
                new ColorRgba(228, 214, 180, (byte)(255f * fade)));
        }
    }
}
