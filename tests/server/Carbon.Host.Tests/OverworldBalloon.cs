// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;

namespace Carbon.Host.Tests;

// The world puts its return balloon on the first flat pad around the spawn, so a test looks it up where the client does.
internal static class OverworldBalloon
{
    /// <summary>Stands the player on free ground beside the balloon and returns the balloon's tile.</summary>
    public static (int X, int Y) WalkTo(AuthoritativeWorld overworld, ulong connectionId)
    {
        (int x, int y) = Of(overworld);
        overworld.Players.TryGetByConnection(connectionId, out PlayerState? state).Should().BeTrue();
        float tile = overworld.TileSize;
        (int bx, int by) = Beside(overworld, x, y);
        overworld.Simulation.Entities.SetTransform(state!.Entity, new Transform2D(new Vector2((bx + 0.5f) * tile, (by + 0.5f) * tile)));
        return (x, y);
    }

    // A body on the balloon itself is pushed off it, which would count as walking away.
    private static (int X, int Y) Beside(AuthoritativeWorld overworld, int x, int y)
    {
        ReadOnlySpan<(int X, int Y)> around = [(x + 1, y), (x - 1, y), (x, y - 1), (x, y + 1)];
        foreach ((int X, int Y) at in around)
        {
            _ = overworld.Chunks.Chunks.LoadTile(at.X, at.Y);
            if (overworld.Chunks.NavGrid.IsWalkable(at.X, at.Y))
            {
                return at;
            }
        }

        throw new InvalidOperationException("No free ground beside the balloon.");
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
