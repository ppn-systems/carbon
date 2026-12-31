// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Persistence;
using Carbon.Application.World.Grounds;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Time;

namespace Carbon.Application.World.Defence;

/// <summary>
/// The raid marks of guard post tiles by owner (ADR-096 D7, D8): the only writer of the marks of the chunk deltas, which
/// it mirrors so that no lookup scans them. Call under the world lock.
/// </summary>
internal sealed class RaidMarks(
    ChunkWorld2D chunkWorld, DirtyChunks unsaved, DefenceGrounds grounds, DefenceRules rules, IWorldClock clock,
    ushort tickRate)
{
    private readonly Dictionary<(int X, int Y, ulong OwnerId), DefenceMark> _marks = new();

    /// <summary>Puts a mark on the tile, for this run and for the store.</summary>
    public void Set(int tileX, int tileY, in DefenceMark mark)
    {
        _marks[(tileX, tileY, mark.OwnerId)] = mark;
        if (chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) && delta is not null)
        {
            delta.Battle.SetDefenceMark(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), in mark);
            unsaved.MarkTileDirty(tileX, tileY);
        }
    }

    /// <summary>Gets the mark of an owner on a tile that has one.</summary>
    public DefenceMark Of(int tileX, int tileY, ulong ownerId) => _marks[(tileX, tileY, ownerId)];

    /// <summary>Lets the plot of a battle that is over rest for the cooldown.</summary>
    public void Rest(DefenceBattle battle) =>
        this.Set(
            battle.PostX,
            battle.PostY,
            DefenceMark.Cooling(battle.OwnerId, battle.CharacterId, clock.CurrentTick + SimulationTicks.Whole((ulong)rules.CooldownSeconds, tickRate)));

    /// <summary>
    /// Finds a plot overlapping this post that still rests from a raid on a linked owner, and the whole seconds it still
    /// will.
    /// </summary>
    public bool IsResting(int postX, int postY, ulong ownerId, out ushort seconds)
    {
        ulong tick = clock.CurrentTick;
        foreach (KeyValuePair<(int X, int Y, ulong OwnerId), DefenceMark> mark in _marks)
        {
            if (mark.Value.IsCoolingAt(tick) && grounds.AreLinked(mark.Key.OwnerId, ownerId) &&
                DefencePlots.Overlap(rules, postX, postY, mark.Key.X, mark.Key.Y))
            {
                seconds = (ushort)Math.Min((mark.Value.CooldownUntilTick - tick) / tickRate, ushort.MaxValue);
                return true;
            }
        }

        seconds = 0;
        return false;
    }
}
