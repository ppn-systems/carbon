// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Contracts.Common;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// The lanterns on the front pillars of a town: every front pillar of the town hub and every one a village built carries one, and two
/// pillars of one stall share a light that falls on the trader behind the counter. A pillar a player built stays dark,
/// because light costs a torch there.
/// </summary>
internal sealed class PillarLampRenderer
{
    // A front pillar has no other pillar this many tiles to the south, and two share a light at most this far apart.
    private const int FrontClearance = 4;
    private const int PairSpan = 4;
    private const float DuskGloom = 0.35f;
    private const float NightGloom = 0.55f;

    private static readonly ColorRgba s_frame = new(0x2B, 0x24, 0x20);
    private static readonly ColorRgba s_glass = new(0xFF, 0xC6, 0x6B);
    private static readonly ColorRgba s_core = new(0xFF, 0xF0, 0xC0);

    private static readonly StationLight s_light = new(default, 140f, 0.55f, new ColorRgba(0xFF, 0xC4, 0x40), 0.03f);

    private readonly VisibleStructureEffectIndex _index = new(StructureKind.RoofPillar);
    private readonly List<(int Tx, int Ty)> _lanterns = [];
    private readonly List<Vector2> _lamps = [];

    /// <summary>Gets the pillars with a lantern, as of the last <see cref="Draw"/>.</summary>
    internal IReadOnlyList<(int Tx, int Ty)> Lanterns => _lanterns;

    /// <summary>Gets where the lights are, as of the last <see cref="Draw"/>.</summary>
    internal IReadOnlyList<Vector2> Lamps => _lamps;

    /// <summary>Draws the lanterns in view and adds the lights that reach it.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="chunkWorld">The world.</param>
    /// <param name="world">Which kind of world it is.</param>
    /// <param name="lights">The frame's lights.</param>
    /// <param name="view">The view in world units.</param>
    /// <param name="scene">What the frame is drawn under.</param>
    /// <param name="gloom">How much lamps show, 0..1.</param>
    public void Draw(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        WorldKind world,
        List<PointLight> lights,
        in RectangleF view,
        in FireScene scene,
        float gloom)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(chunkWorld);
        if (_index.Refresh(chunkWorld))
        {
            this.Hang(chunkWorld, world);
        }

        float tileSize = chunkWorld.TileSize;
        float cell = scene.Cell;
        foreach ((int tx, int ty) in _lanterns)
        {
            Vector2 at = new((tx + 0.5f) * tileSize, (ty + 0.25f) * tileSize);
            if (at.X < view.X - tileSize || at.X > view.X + view.Width + tileSize ||
                at.Y < view.Y - tileSize || at.Y > view.Y + view.Height + tileSize)
            {
                continue;
            }

            Vector2 origin = WildPixels.Snap(at - new Vector2(cell * 1.5f, cell * 2f), cell);
            WildPixels.Block(batch, origin, 0, 0, 3, 4, s_frame, cell);
            WildPixels.Block(batch, origin, 0, 1, 3, 2, s_glass, cell);
            WildPixels.Block(batch, origin, 1, 1, 1, 2, s_core, cell);
        }

        float share = Math.Clamp((gloom - DuskGloom) / (NightGloom - DuskGloom), 0f, 1f);
        if (share <= 0f)
        {
            return;
        }

        for (int i = 0; i < _lamps.Count; i++)
        {
            float seed = AmbientAnimator.Hash01(2003u, i);
            StationLights.Shine(lights, in s_light, _lamps[i], scene.Time, seed, scene.SteadyLight, in view, share);
        }
    }

    private void Hang(ChunkWorld2D chunkWorld, WorldKind world)
    {
        _lanterns.Clear();
        _lamps.Clear();
        float tileSize = chunkWorld.TileSize;
        foreach ((int tx, int ty) in _index.GetSpan(StructureKind.RoofPillar))
        {
            // The record says who built it: a player's pillar stays dark, also inside a village.
            bool town = world == WorldKind.TownHub ||
                (chunkWorld.Construction.TryGetRecord(tx, ty, out StructureRecord record) && record.OwnerId == StructureOwners.Village);
            if (town && IsFront(chunkWorld.Buildings, tx, ty))
            {
                _lanterns.Add((tx, ty));
            }
        }

        // West to east, row by row, so that two pillars of one stall meet as a pair.
        _lanterns.Sort(static (a, b) => a.Ty != b.Ty ? a.Ty.CompareTo(b.Ty) : a.Tx.CompareTo(b.Tx));
        for (int i = 0; i < _lanterns.Count; i++)
        {
            (int tx, int ty) = _lanterns[i];
            bool paired = i + 1 < _lanterns.Count && _lanterns[i + 1].Ty == ty && _lanterns[i + 1].Tx - tx <= PairSpan;
            if (paired)
            {
                float middle = (tx + _lanterns[i + 1].Tx + 1) * 0.5f * tileSize;
                _lamps.Add(new Vector2(middle, (ty + 0.5f - 1.5f) * tileSize));
                i++;
            }
            else
            {
                _lamps.Add(new Vector2((tx + 0.5f) * tileSize, (ty + 0.25f) * tileSize));
            }
        }
    }

    private static bool IsFront(BuildingGrid buildings, int tx, int ty)
    {
        for (int south = 1; south <= FrontClearance; south++)
        {
            if (buildings.TryGetStructure(tx, ty + south, out StructureTile tile) && tile.Type == StructureKind.RoofPillar && !tile.IsDestroyed)
            {
                return false;
            }
        }

        return true;
    }
}
