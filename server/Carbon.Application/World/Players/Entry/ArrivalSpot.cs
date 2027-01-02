// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Core;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;

namespace Carbon.Application.World.Players.Entry;

/// <summary>Where a character stands when they enter.</summary>
internal sealed class ArrivalSpot(DebugArrival debug, WorldTraits traits, ChunkWorld2D chunkWorld, float tileSize)
{
    /// <summary>
    /// The saved position, or the sanctuary for a character saved dead (ADR-031) and for a hub position that is empty or
    /// inside something solid. A debug override wins.
    /// </summary>
    public Vector2 Choose(CharacterRecord character, bool diedBeforeLogout)
    {
        bool invalidHubPosition = traits.IsTown && (
            (character.PositionX == 0f && character.PositionY == 0f) ||
            chunkWorld.Generator.SampleTile(
                TileSpace.TileOf(character.PositionX, tileSize),
                TileSpace.TileOf(character.PositionY, tileSize)).IsSolid);
        // ADR-227 D8: whoever left the game in lava comes back at its edge.
        return debug.SpawnPosition
            ?? (diedBeforeLogout || invalidHubPosition
                ? chunkWorld.SpawnWorldPosition
                : LavaShore.Ashore(chunkWorld, new Vector2(character.PositionX, character.PositionY)));
    }
}
