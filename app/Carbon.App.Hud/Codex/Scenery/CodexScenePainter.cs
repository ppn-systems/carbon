// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Carbon.App.Hud.Minimap;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.World.Ruins;
using Carbon.App.Rendering.World.Structures.Lighting;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Biomes;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Interface;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Data;

namespace Carbon.App.Hud.Codex.Scenery;

/// <summary>Draws a <see cref="CodexScene"/> into a box: its ground over the whole box, what stands on it fitted inside.</summary>
internal static class CodexScenePainter
{
    private const float Tile = 32f;
    private const float Margin = 3f;

    // A person is drawn this tall, and takes this much room across.
    private const float PersonHeight = 48f;
    private const float PersonWidth = 32f;

    // A picture of a few small things is not blown up past this, so they keep their size beside the big ones.
    private const float LeastTiles = 1.8f;

    // The lighthouse's art is its footing: the game paints the tower in cells of this many art units, from the middle of
    // the south edge of its three by two tiles (ADR-210).
    private const float TowerCell = 2f;
    private static readonly Vector2 s_towerFoot = new(Tile * 1.5f, Tile * 2f);

    // The art of a tall piece of the ruins is its footing too: the piece itself is painted in cells, from the middle of
    // the south edge of its tiles. A page paints its first look, once.
    private const float RuinCell = Tile / RuinPiecePainter.CellsPerTile;
    private static readonly RuinPicture?[] s_ruins = new RuinPicture?[RuinPictures.Kinds];
    private static readonly Lazy<RuinPicture> s_brokenWall = new(BrokenWallPainter.Compose);

    // Where the ground's own details lie, in parts of the box.
    private static readonly Vector2[] s_details = [new(0.08f, 0.12f), new(0.62f, 0.06f), new(0.34f, 0.52f), new(0.78f, 0.6f), new(0.1f, 0.72f)];

    private static readonly ColorRgba s_dim = new(0x0E, 0x13, 0x1F, 190);

    /// <summary>
    /// Draws the picture; <paramref name="dim"/> lays a veil over one of a thing not yet found, and
    /// <paramref name="cells"/> paints what the game paints in cells on the same batch.
    /// </summary>
    public static void Draw(
        GeometryBatch batch, IVectorArtLibrary? art, CodexScene scene, in RectangleF box, bool dim, GeometryCellCanvas? cells = null)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(scene);
        CompiledBiomeArt? ground = null;
        _ = art?.TryGetBiome((byte)scene.Ground, out ground);
        batch.FillRectangle(box, ground?.Ground.Color ?? MinimapPalette.GetBiomeColor(scene.Ground, art));
        if (art is not null)
        {
            if (ground is not null)
            {
                DrawDetails(batch, ground, in box);
            }

            DrawStamps(batch, art, scene, in box, cells);
        }

        if (dim)
        {
            batch.FillRectangle(box, s_dim);
        }
    }

    /// <summary>Gets what the stamps cover, in art units of the picture; <see langword="false"/> when the art draws none.</summary>
    internal static bool TryMeasure(IVectorArtLibrary art, CodexScene scene, out Vector2 min, out Vector2 max)
    {
        min = new Vector2(float.MaxValue);
        max = new Vector2(float.MinValue);
        for (int i = 0; i < scene.Stamps.Length; i++)
        {
            CodexStamp stamp = scene.Stamps[i];
            Vector2 origin = new Vector2(stamp.X, stamp.Y) * Tile;
            if (stamp.Npc != 0)
            {
                min = Vector2.Min(min, origin - new Vector2(PersonWidth * 0.5f, PersonHeight));
                max = Vector2.Max(max, origin + new Vector2(PersonWidth * 0.5f, 0f));
                continue;
            }

            Grow(ShapesOf(art, stamp, out CompiledVectorShape[] crown), origin, ref min, ref max);
            Grow(crown, origin, ref min, ref max);
            if (stamp.Structure == StructureKind.Lighthouse)
            {
                Vector2 foot = origin + s_towerFoot;
                min = Vector2.Min(min, foot + (new Vector2(-LighthousePainter.HalfWidth, LighthousePainter.TopRow) * TowerCell));
                max = Vector2.Max(max, foot + (new Vector2(LighthousePainter.HalfWidth, 0f) * TowerCell));
            }
            else if (TryRuin(stamp, out RuinPicture? ruin, out Vector2 ruinFoot))
            {
                Vector2 corner = origin + ruinFoot - (new Vector2(ruin.AnchorX, ruin.Foot) * RuinCell);
                min = Vector2.Min(min, corner);
                max = Vector2.Max(max, corner + (new Vector2(ruin.Width, ruin.Height) * RuinCell));
            }
        }

        return min.X <= max.X;
    }

    // What a page paints in cells: a tall piece, or a broken wall.
    private static bool TryRuin(CodexStamp stamp, [NotNullWhen(true)] out RuinPicture? picture, out Vector2 foot)
    {
        picture = null;
        foot = default;
        if (stamp.Laid)
        {
            picture = s_brokenWall.Value;
            foot = new Vector2(Tile * 0.5f, Tile);
            return true;
        }

        if (!RuinPiecePainter.TryKind(stamp.Structure, out RuinPieceKind kind))
        {
            return false;
        }

        picture = s_ruins[(int)kind] ??= RuinPiecePainter.Compose(kind, 0);
        foot = new Vector2(Tile * RuinPiecePainter.WidthOf(kind) * 0.5f, Tile);
        return true;
    }

    private static void Grow(CompiledVectorShape[] shapes, Vector2 origin, ref Vector2 min, ref Vector2 max)
    {
        if (shapes.Length == 0)
        {
            return;
        }

        BiomeDecalVariant bounds = BiomeDecalLayer.Measure(shapes);
        min = Vector2.Min(min, origin + bounds.Min);
        max = Vector2.Max(max, origin + bounds.Max);
    }

    private static CompiledVectorShape[] ShapesOf(IVectorArtLibrary art, CodexStamp stamp, out CompiledVectorShape[] crown)
    {
        crown = [];
        if (stamp.Laid)
        {
            return [];
        }

        if (stamp.Prop != MapPropKind.None)
        {
            if (!art.TryGetProp((byte)stamp.Prop, out CompiledPropArt? prop))
            {
                return [];
            }

            if (prop.CanopyCrowns.Length > 0)
            {
                crown = prop.CanopyCrowns[0][0];
            }

            return prop.GroundBodies[0][0];
        }

        return art.TryGetStructure((byte)stamp.Structure, out CompiledStructureArt? structure) ? structure.Shapes : [];
    }

    private static void DrawStamps(GeometryBatch batch, IVectorArtLibrary art, CodexScene scene, in RectangleF box, GeometryCellCanvas? cells)
    {
        if (!TryMeasure(art, scene, out Vector2 min, out Vector2 max))
        {
            return;
        }

        Vector2 size = Vector2.Max(max - min, new Vector2(LeastTiles * Tile));
        float scale = MathF.Min((box.Width - (Margin * 2f)) / size.X, (box.Height - (Margin * 2f)) / size.Y);

        // Centred across and standing near the foot of the box.
        float left = box.X + (box.Width * 0.5f) - ((min.X + max.X) * 0.5f * scale);
        float top = box.Bottom - Margin - (max.Y * scale) - MathF.Max(0f, (box.Height - (Margin * 2f) - ((max.Y - min.Y) * scale)) * 0.3f);
        Vector2 corner = new(left, top);
        for (int i = 0; i < scene.Stamps.Length; i++)
        {
            CodexStamp stamp = scene.Stamps[i];
            Vector2 origin = corner + (new Vector2(stamp.X, stamp.Y) * Tile * scale);
            if (stamp.Npc != 0)
            {
                if (art.TryGetNpc(stamp.Npc, out CompiledVectorRig? rig))
                {
                    InterfaceArt.Figure(batch, rig, origin, PersonHeight * scale, Direction8.South, art, 0f);
                }

                continue;
            }

            InterfaceArt.Shapes(batch, ShapesOf(art, stamp, out CompiledVectorShape[] crown), origin, scale);
            if (crown.Length > 0)
            {
                InterfaceArt.Shapes(batch, crown, origin, scale);
            }

            if (stamp.Structure == StructureKind.Lighthouse && cells is not null)
            {
                cells.CellSize = TowerCell * scale;
                cells.Origin = origin + (s_towerFoot * scale);
                LighthousePainter.Paint(cells, lit: false);
            }
            else if (cells is not null && TryRuin(stamp, out RuinPicture? ruin, out Vector2 ruinFoot))
            {
                cells.CellSize = RuinCell * scale;
                cells.Origin = origin + ((ruinFoot - (new Vector2(ruin.AnchorX, ruin.Foot) * RuinCell)) * scale);
                RuinPalette palette = RuinPalette.Of(scene.Ground);
                foreach (ref readonly RuinRun run in ruin.Runs)
                {
                    cells.Fill(run.X, run.Y, run.Width, run.Height, palette[run.Ink]);
                }
            }
        }
    }

    private static void DrawDetails(GeometryBatch batch, CompiledBiomeArt ground, in RectangleF box)
    {
        CompiledVectorShape[][] variants = ground.Details.Variants;
        float scale = MathF.Min(1f, box.Height / (Tile * 2.5f));
        float side = Tile * scale;
        for (int i = 0; variants.Length > 0 && i < s_details.Length; i++)
        {
            Vector2 at = new(box.X + (s_details[i].X * (box.Width - side)), box.Y + (s_details[i].Y * (box.Height - side)));
            InterfaceArt.Shapes(batch, variants[i % variants.Length], at, scale);
        }
    }
}
