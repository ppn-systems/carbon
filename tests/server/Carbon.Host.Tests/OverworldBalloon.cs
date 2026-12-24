// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Maps.Building.Structures;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;

namespace Carbon.Host.Tests;

// The world puts its return balloon on the first flat pad around the spawn, so a test looks it up where the client does.
internal static class OverworldBalloon
{
    /// <summary>Puts the player on the balloon and returns its tile.</summary>
    public static (int X, int Y) WalkTo(AuthoritativeWorld overworld, ulong connectionId)
    {
        (int x, int y) = Of(overworld);
        overworld.Players.TryGetByConnection(connectionId, out PlayerState? state).Should().BeTrue();
        float tile = overworld.TileSize;
        overworld.Simulation.Entities.SetTransform(state!.Entity, new Transform2D(new Vector2((x + 0.5f) * tile, (y + 0.5f) * tile)));
        return (x, y);
    }

    public static (int X, int Y) Of(AuthoritativeWorld overworld)
    {
        (int sx, int sy) = overworld.Chunks.SpawnTile;
        for (int dy = -13; dy <= 13; dy++)
        {
            for (int dx = -13; dx <= 13; dx++)
            {
                if (overworld.Chunks.Buildings.TryGetStructure(sx + dx, sy + dy, out StructureTile tile) && tile.Type == StructureKind.AirshipBalloon)
                {
                    return (sx + dx, sy + dy);
                }
            }
        }

        throw new InvalidOperationException("The overworld has no balloon beside its spawn.");
    }
}
