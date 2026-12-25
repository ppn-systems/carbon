// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Defence;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Farming;

/// <summary>
/// Which plots the sprinklers of one world water (ADR-125): the sprinklers, kept in step with the structures, and the
/// one rule of what they cover. It changes no plot. Call under the world lock.
/// </summary>
internal sealed class SprinklerCoverage
{
    private readonly ChunkWorld2D _chunkWorld;
    private readonly ConstructionService _construction;
    private readonly DefenceGrounds _defence;
    private readonly FarmingRules? _rules;
    private readonly SprinklerBook _sprinklers = new();

    public SprinklerCoverage(ChunkWorld2D chunkWorld, ConstructionService construction, DefenceGrounds defence, FarmingRules? rules)
    {
        _chunkWorld = chunkWorld;
        _construction = construction;
        _defence = defence;
        _rules = rules;
    }

    public int CountOf(ulong ownerId) => _sprinklers.CountOf(ownerId);

    /// <summary>Reads the tile again; returns whether what its sprinkler does has changed.</summary>
    public bool Reconcile(int tileX, int tileY)
    {
        Sprinkler? now = null;
        if (_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile tile) && FarmingRules.IsSprinkler(tile.Type) && !tile.IsDestroyed)
        {
            ulong owner = _chunkWorld.Construction.TryGetRecord(tileX, tileY, out StructureRecord record) ? record.OwnerId : 0;
            now = new Sprinkler(owner, _rules!.SprinklerRadiusOf(tile.Type));
        }
        else if (_chunkWorld.Construction.TryGetSiteAt(tileX, tileY, out _, out _, out ConstructionSite site) && FarmingRules.IsSprinkler(site.Type))
        {
            now = new Sprinkler(site.OwnerId, Radius: 0);
        }
        else if (_sprinklers.TryGet(tileX, tileY, out Sprinkler broken) && _defence.IsLocked(tileX, tileY) &&
            _defence.TryGetRuin(tileX, tileY, out DefenceRuin? ruin) && FarmingRules.IsSprinkler(ruin!.Type))
        {
            now = broken with { Radius = 0 }; // Still its owner's while it waits to be built again (ADR-113).
        }

        return _sprinklers.Set(tileX, tileY, now);
    }

    /// <summary>Reads every sprinkler and blueprint of the saved chunks.</summary>
    public void Import()
    {
        if (_rules is null)
        {
            return;
        }

        ReadOnlySpan<ChunkDelta> deltas = _chunkWorld.Deltas;
        foreach (ChunkDelta delta in deltas)
        {
            foreach (int key in delta.Buildings.Structures.Keys)
            {
                _ = this.Reconcile((delta.ChunkX * Chunk2D.Size) + (key % Chunk2D.Size), (delta.ChunkY * Chunk2D.Size) + (key / Chunk2D.Size));
            }

            foreach (int key in delta.Buildings.Sites.Keys)
            {
                _ = this.Reconcile((delta.ChunkX * Chunk2D.Size) + (key % Chunk2D.Size), (delta.ChunkY * Chunk2D.Size) + (key / Chunk2D.Size));
            }
        }
    }

    /// <summary>
    /// Gets whether a sprinkler waters the plot: one of its owner or of a player who trusts them (ADR-125 D2), leaving
    /// out those on the tiles of <paramref name="except"/>.
    /// </summary>
    public bool Covers(FarmPlot plot, List<(int X, int Y)>? except = null) => this.Covers(plot.TileX, plot.TileY, plot.OwnerId, except);

    /// <summary>Gets whether a sprinkler waters a plot of <paramref name="ownerId"/> on the tile.</summary>
    public bool Covers(int tileX, int tileY, ulong ownerId, List<(int X, int Y)>? except = null)
    {
        const int Reach = FarmingRules.MaxSprinklerRadius;
        for (int dy = -Reach; dy <= Reach; dy++)
        {
            for (int dx = -Reach; dx <= Reach; dx++)
            {
                (int x, int y) = (tileX + dx, tileY + dy);
                if (_sprinklers.TryGet(x, y, out Sprinkler sprinkler) &&
                    Math.Max(Math.Abs(dx), Math.Abs(dy)) <= sprinkler.Radius && sprinkler.OwnerId != 0 &&
                    _construction.Permissions.CanModify(ownerId, sprinkler.OwnerId) &&
                    except?.Contains((x, y)) != true)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
