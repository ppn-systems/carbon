// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Painting;
using Carbon.App.VectorArt.Rendering.Props;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.World.Props;

/// <summary>
/// Draws the great rock (ADR-228 D1): its colours follow the kind of mine it stands in and nothing else, so that all of a
/// place look alike, and it cracks in three stages as it is worn. Allocates nothing.
/// </summary>
internal static class GreatRockPainter
{
    private const float CellUnits = 2f;

    // The cracks in world units from the foot of the rock, as runs of cells; each stage adds to the ones before.
    private static readonly (int X, int Y, int ToX, int ToY)[] s_cracks =
    [
        (2, -40, -2, -30), (-2, -30, 4, -22),
        (4, -22, -6, -12), (-6, -12, -2, -4), (4, -22, 16, -18),
        (-6, -12, -20, -8), (-2, -4, 6, 4), (6, 4, 2, 14), (16, -18, 26, -6), (-20, -8, -24, 4), (-2, -30, -16, -34),
    ];

    private static readonly int[] s_crackRuns = [2, 5, 11];

    /// <summary>Gets the kind of mine a rock stands in.</summary>
    public static MineKind MineOf(ChunkWorld2D world, in MapProp prop) =>
        world.Generator.Caves?.MineOfTile(
            TileSpace.TileOf(prop.WorldPositionX, world.TileSize), TileSpace.TileOf(prop.WorldPositionY, world.TileSize))
        ?? MineKind.Stone;

    /// <summary>Draws a standing or a splitting rock.</summary>
    public static void Draw(
        GeometryBatch batch, in MapProp prop, IVectorArtLibrary? art, MineKind mine, Vector2 shakeOffset = default,
        float hitFlash = 0f, float scaleY = 1f, byte alpha = 255)
    {
        if (art is null || !art.TryGetProp((byte)MapPropKind.GreatRock, out CompiledPropArt? rock))
        {
            return;
        }

        CompiledVectorShape[][] palettes = rock.GroundBodies[0];
        float size = prop.Radius / rock.DesignRadius;
        Vector2 origin = prop.WorldPosition + shakeOffset;
        ShapeListPainter.Draw(batch, palettes[(int)mine % palettes.Length], origin, size, size * scaleY, hitFlash, alpha: alpha);
        Crack(batch, origin, new Vector2(size, size * scaleY), PropDamage.StageOf(in prop), alpha);
    }

    /// <summary>Draws what is left of a broken rock.</summary>
    public static void DrawRemnant(GeometryBatch batch, in MapProp prop, IVectorArtLibrary? art, MineKind mine)
    {
        if (art is null || !art.TryGetProp((byte)MapPropKind.GreatRock, out CompiledPropArt? rock) || rock.RemnantVariants.Length == 0)
        {
            return;
        }

        float size = prop.Radius / rock.DesignRadius;
        ShapeListPainter.Draw(batch, rock.RemnantVariants[(int)mine % rock.RemnantVariants.Length], prop.WorldPosition, size, size, 0f);
    }

    private static void Crack(GeometryBatch batch, Vector2 origin, Vector2 scale, int stage, byte alpha)
    {
        if (stage == 0)
        {
            return;
        }

        float pixel = batch.MinLineThickness;
        float cell = pixel > 0f ? MathF.Max(1f, MathF.Round(CellUnits / pixel)) * pixel : CellUnits;
        ColorRgba crack = new(16, 18, 28, alpha);
        ColorRgba bevel = new(226, 232, 240, (byte)(120 * alpha / 255));
        for (int i = 0; i < s_crackRuns[stage - 1]; i++)
        {
            (int x, int y, int toX, int toY) = s_cracks[i];
            Vector2 from = origin + (new Vector2(x, y) * scale);
            Vector2 to = origin + (new Vector2(toX, toY) * scale);
            int steps = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(from, to) / cell));
            for (int step = 0; step <= steps; step++)
            {
                Vector2 at = Vector2.Lerp(from, to, step / (float)steps);
                float left = MathF.Floor(at.X / cell) * cell;
                float top = MathF.Floor(at.Y / cell) * cell;
                batch.FillRectangle(new RectangleF(left + cell, top, cell, cell), bevel);
                batch.FillRectangle(new RectangleF(left, top, cell, cell), crack);
            }
        }
    }
}
