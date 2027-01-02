// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.Rendering.World.Structures;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>
/// The tall pieces of the ruins in view: each stands among the figures by the south edge of its tiles and is seen through
/// where the hero stands behind it. The list of pieces is made again only when the structures or the loaded chunks change,
/// so a steady frame allocates nothing.
/// </summary>
internal sealed class RuinRenderer(HeroSight sight)
{
    private const ulong KeyTag = 3UL << 62;

    private readonly VisibleStructureEffectIndex _index = new(
        StructureKind.HomeHearth, StructureKind.RootColumn, StructureKind.EmberBowl, StructureKind.GatePillar,
        StructureKind.MinersShelter, StructureKind.LeftThing, StructureKind.KneelingFigure);

    private readonly List<RuinStanding> _pieces = new(64);
    private GeometryCellCanvas? _canvas;
    private GeometryBatch? _batch;

    /// <summary>Gets the pictures the pieces are drawn with.</summary>
    public RuinPictures Pictures { get; } = new();

    /// <summary>Gets every piece of the loaded chunks.</summary>
    public ReadOnlySpan<RuinStanding> Pieces => CollectionsMarshal.AsSpan(_pieces);

    /// <summary>Puts the pieces in view into the depth order. One whose picture is not there yet shows its footing.</summary>
    public void Collect(in WorldFrame frame, DepthOrder order)
    {
        this.Pictures.Stand(frame.Chunks.Generator is UnderworldWorldGenerator);
        if (_index.Refresh(frame.Chunks))
        {
            this.Rebuild(frame.Chunks);
        }

        float cell = CellFor(frame.ArtPixel, frame.TileSize);
        ReadOnlySpan<RuinStanding> pieces = this.Pieces;
        for (int i = 0; i < pieces.Length; i++)
        {
            if (this.Pictures.Of(pieces[i].Kind, pieces[i].Look) is { } picture &&
                frame.View.Rect.Overlaps(Box(picture, pieces[i].Foot, cell)))
            {
                order.Add(new DepthKey(pieces[i].Foot.Y, DepthKind.RuinPiece, i));
            }
        }
    }

    /// <summary>Draws one piece.</summary>
    public void Draw(in WorldFrame frame, GeometryBatch batch, int index)
    {
        RuinStanding piece = this.Pieces[index];
        if (this.Pictures.Of(piece.Kind, piece.Look) is not { } picture)
        {
            return;
        }

        if (!ReferenceEquals(_batch, batch))
        {
            _batch = batch;
            _canvas = new GeometryCellCanvas(batch);
        }

        float cell = CellFor(frame.ArtPixel, frame.TileSize);
        Vector2 foot = frame.ArtPixel > 0f ? WildPixels.Snap(piece.Foot, frame.ArtPixel) : piece.Foot;
        RectangleF drawn = Box(picture, foot, cell);
        ulong key = KeyTag | ((ulong)(uint)foot.X << 31) | (uint)foot.Y;
        GeometryCellCanvas canvas = _canvas!;
        canvas.CellSize = cell;
        canvas.Origin = new Vector2(drawn.X, drawn.Y);
        canvas.Opacity = sight.Trunk(key, in drawn, foot.Y) / 255f;
        RuinPalette palette = RuinPalette.Of(piece.Region);
        float breath = RuinBreath.Of(frame.Time, Seed(foot), frame.Feel.ReduceMotion || frame.Feel.ReduceFlashes);
        foreach (ref readonly RuinRun run in picture.Runs)
        {
            ColorRgba colour = palette[run.Ink];
            if (run.Ink is RuinInk.EmberDeep or RuinInk.Ember or RuinInk.EmberHot)
            {
                colour = Glow(colour, breath);
            }

            canvas.Fill(run.X, run.Y, run.Width, run.Height, colour);
        }

        canvas.Opacity = 1f;
    }

    // The art pixel where it makes a picture about as wide as its tiles, else the picture's own twentieth of a tile.
    private static float CellFor(float art, float tile)
    {
        float own = tile / RuinPiecePainter.CellsPerTile;
        float whole = art > 0f ? art * MathF.Max(1f, MathF.Round(own / art)) : own;
        return MathF.Abs(whole - own) <= own * 0.1f ? whole : own;
    }

    private static RectangleF Box(RuinPicture picture, Vector2 foot, float cell) => new(
        foot.X - (picture.AnchorX * cell), foot.Y - (picture.Foot * cell), picture.Width * cell, picture.Height * cell);

    private static float Seed(Vector2 foot) => CellHash.Value((int)foot.X, (int)foot.Y);

    private static ColorRgba Glow(ColorRgba ember, float share) => new(
        (byte)Math.Min(255f, ember.R * share), (byte)Math.Min(255f, ember.G * share), (byte)Math.Min(255f, ember.B * share));

    // The tile of the ruin's focus: where its figures look and, beside a gate that shows no side, where its arch leans.
    private static bool TryFocus(ChunkWorld2D world, int tx, int ty, out int focusX)
    {
        focusX = 0;
        if (world.Generator is not IPlaceWorld places)
        {
            return false;
        }

        foreach (PlaceSites sites in places.Places)
        {
            if (sites is UnderworldYardSites yard && yard.TryFindNearest(tx, ty, 1, out PlaceSite site) && yard.Covers(in site, tx, ty))
            {
                focusX = yard.PlanOf(in site).FocusX;
                return true;
            }
        }

        return false;
    }

    // A figure looks at the middle of its court, and a gate's arch leans into its gap: away from the wall it ends.
    private static int LookOf(ChunkWorld2D world, RuinPieceKind kind, int tx, int ty)
    {
        int chance = CellHash.Value(tx, ty) < 0.5f ? 0 : 1;
        if (kind == RuinPieceKind.GatePillar)
        {
            bool west = IsWall(world, tx - 1, ty);
            if (west != IsWall(world, tx + 1, ty))
            {
                return west ? 0 : 1;
            }
        }

        return kind is RuinPieceKind.GatePillar or RuinPieceKind.KneelingFigure && TryFocus(world, tx, ty, out int focusX) && focusX != tx
            ? focusX > tx ? 0 : 1
            : chance;
    }

    private static bool IsWall(ChunkWorld2D world, int tx, int ty) =>
        world.Buildings.TryGetStructure(tx, ty, out StructureTile beside) && beside.Type == StructureKind.RuinedWall;

    private void Rebuild(ChunkWorld2D world)
    {
        _pieces.Clear();
        float tile = world.TileSize;
        for (int k = 0; k < RuinPictures.Kinds; k++)
        {
            RuinPieceKind kind = (RuinPieceKind)k;
            StructureKind structure = (StructureKind)((int)StructureKind.HomeHearth + k);
            int wide = kind is RuinPieceKind.HomeHearth or RuinPieceKind.EmberBowl or RuinPieceKind.MinersShelter ? 3 : 1;
            foreach ((int tx, int ty) in _index.GetSpan(structure))
            {
                // A wide piece is one: it is drawn from its west tile.
                if (wide > 1 && (!world.Records.TryGetRecord(tx, ty, out StructureRecord record) ||
                    record.AnchorOffsetX != 0 || record.AnchorOffsetY != 0))
                {
                    continue;
                }

                ChunkTile at = ChunkTile.Of(tx, ty);
                BiomeKind region = world.Chunks.GetOrCreate(at.ChunkX, at.ChunkY).GetTile(at.LocalX, at.LocalY).Biome;
                _pieces.Add(new RuinStanding(
                    new Vector2((tx + (wide * 0.5f)) * tile, (ty + 1f) * tile), kind, LookOf(world, kind, tx, ty), region));
            }
        }
    }
}
