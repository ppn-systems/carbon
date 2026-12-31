// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Application.World.Core.Text;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Travel;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.FastTravel;

/// <summary>The names players give their waystones (ADR-126 D8), and the name that stands at a place.</summary>
internal sealed class WaystoneNames(
    Lock gate,
    PlayerRegistry players,
    ChunkWorld2D chunkWorld,
    StationAccess access,
    ChatProfanityMask? nameMask,
    Action<int, int> markChunkDirty)
{
    /// <summary>Gets the name of the structure on the tile, or an empty string.</summary>
    public string NameAt(int tileX, int tileY)
    {
        lock (gate)
        {
            return chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) && delta is not null
                ? delta.Contents.StructureNameAt(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY))
                : string.Empty;
        }
    }

    /// <summary>
    /// Names a waystone of the player on the tick (ADR-126 D8): in reach, theirs, and a name the rules allow. An empty
    /// name clears it. Call under the world lock.
    /// </summary>
    public OpStatus RenameLocked(ulong connectionId, int tileX, int tileY, string name)
    {
        if (!players.TryGetByConnection(connectionId, out PlayerState? state))
        {
            return OpStatus.Forbidden;
        }

        if (!chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) ||
            structure.Type != StructureKind.Waystone ||
            structure.IsDestroyed ||
            !chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) ||
            delta is null)
        {
            return OpStatus.NotFound;
        }

        if (!access.IsNearLocked(state, tileX, tileY, StructureKind.Waystone))
        {
            return OpStatus.OutOfRange;
        }

        if (!chunkWorld.Records.TryGetRecord(tileX, tileY, out StructureRecord record) ||
            record.OwnerId != StructureOwners.OwnerIdOf(state.SourceCharacter.Id))
        {
            return OpStatus.Forbidden;
        }

        if (!this.IsAllowed(name))
        {
            return OpStatus.Invalid;
        }

        delta.Contents.SetStructureName(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), name);
        markChunkDirty(tileX, tileY);
        return OpStatus.Ok;
    }

    // ADR-126 D8: the characters of a character name, and none of the masked words of chat.json.
    private bool IsAllowed(string name)
    {
        if (name.Length > WaystoneLimits.MaxNameLength)
        {
            return false;
        }

        foreach (char c in name)
        {
            if (!CharacterNameRules.IsAllowedChar(c))
            {
                return false;
            }
        }

        return nameMask is null || string.Equals(nameMask.Apply(name), name, StringComparison.Ordinal);
    }
}
