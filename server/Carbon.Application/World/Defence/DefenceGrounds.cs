// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Defence;

/// <summary>
/// The plots under attack (ADR-096): which structures belong to them, which broken tiles are locked until the battle
/// ends, and the record of what broke. The record lives in the chunk delta, so a restart cannot lose it. Called only
/// under the world lock; queries allocate nothing.
/// </summary>
internal sealed class DefenceGrounds(
    ChunkWorld2D chunkWorld, BuildPermissionTable permissions, Action<int, int> markDirty, DefenceRules rules)
{
    private readonly HashSet<(int X, int Y)> _locked = new();

    /// <summary>Gets the running battles.</summary>
    public List<DefenceBattle> Battles { get; } = new(8);

    /// <summary>Gets whether any tile is locked.</summary>
    public bool HasLocks => _locked.Count > 0;

    /// <summary>Gets whether a structure broke on the tile and its battle still runs.</summary>
    public bool IsLocked(int tileX, int tileY) => _locked.Contains((tileX, tileY));

    /// <summary>Puts a new battle on a guard post, under the world's raid rules.</summary>
    public DefenceBattle Open(int postX, int postY, ulong ownerId, Guid characterId, int level)
    {
        DefenceBattle battle = new(postX, postY, ownerId, characterId, level, rules);
        this.Battles.Add(battle);
        return battle;
    }

    /// <summary>
    /// Gets the battle whose plot the structure on a tile belongs to: within the plot radius of the post, and owned by
    /// the plot's owner or a linked owner.
    /// </summary>
    public DefenceBattle? PlotAt(int tileX, int tileY)
    {
        if (this.Battles.Count == 0 || !chunkWorld.Construction.TryGetRecord(tileX, tileY, out StructureRecord record))
        {
            return null;
        }

        foreach (DefenceBattle battle in this.Battles)
        {
            if (DefencePlots.InPlot(rules, battle.PostX, battle.PostY, tileX, tileY) &&
                this.AreLinked(record.OwnerId, battle.OwnerId))
            {
                return battle;
            }
        }

        return null;
    }

    /// <summary>Gets whether two owners share plots.</summary>
    public bool AreLinked(ulong first, ulong second) => DefencePlots.AreLinked(permissions, first, second);

    /// <summary>Records a structure the battle destroyed: its content moves into the record and its tiles lock.</summary>
    public void Record(DefenceBattle battle, int anchorX, int anchorY, DefenceRuin ruin)
    {
        if (!this.TryGetDelta(anchorX, anchorY, out ChunkDelta? delta))
        {
            return;
        }

        int localX = Chunk2D.ToLocalCoord(anchorX);
        int localY = Chunk2D.ToLocalCoord(anchorY);
        if (delta!.Contents.TryGetFurnace(localX, localY, out FurnaceState furnace))
        {
            ruin = ruin with { Furnace = furnace };
            delta.Contents.SetFurnace(localX, localY, default);
        }

        delta.Battle.SetRuin(localX, localY, ruin);
        battle.Broken.Add((anchorX, anchorY));
        for (int i = 0; i < ruin.Width * ruin.Height; i++)
        {
            _ = _locked.Add((anchorX + (i % ruin.Width), anchorY + (i / ruin.Width)));
        }

        markDirty(anchorX, anchorY);
    }

    /// <summary>Gets the record anchored on a tile.</summary>
    public bool TryGetRuin(int anchorX, int anchorY, out DefenceRuin? ruin)
    {
        ruin = null;
        return this.TryGetDelta(anchorX, anchorY, out ChunkDelta? delta) &&
            delta!.Battle.Ruins.TryGetValue(ChunkDelta.ToLocalIndex(Chunk2D.ToLocalCoord(anchorX), Chunk2D.ToLocalCoord(anchorY)), out ruin);
    }

    /// <summary>Unlocks a record's tiles and, once the structure stands again, forgets it.</summary>
    public void Release(int anchorX, int anchorY, DefenceRuin ruin, bool restored)
    {
        for (int i = 0; i < ruin.Width * ruin.Height; i++)
        {
            _ = _locked.Remove((anchorX + (i % ruin.Width), anchorY + (i / ruin.Width)));
        }

        if (restored && this.TryGetDelta(anchorX, anchorY, out ChunkDelta? delta))
        {
            _ = delta!.Battle.RemoveRuin(Chunk2D.ToLocalCoord(anchorX), Chunk2D.ToLocalCoord(anchorY));
            markDirty(anchorX, anchorY);
        }
    }

    private bool TryGetDelta(int tileX, int tileY, out ChunkDelta? delta) =>
        chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out delta) && delta is not null;
}
