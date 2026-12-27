// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common.Worlds;

namespace Carbon.Application.World.Treasure;

/// <summary>This world as a place of hunts: whether they run here (ADR-088: the overworld only) and where a tile lies.</summary>
internal sealed class HuntingGround(WorldKind worldKind, string worldId, float tileSize)
{
    public string WorldId => worldId;

    public bool HostsHunts => worldKind == WorldKind.Overworld;

    public float TileSize => tileSize;

    public Vector2 CentreOf(int tileX, int tileY) => new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);

    public (int X, int Y) TileAt(Vector2 position) =>
        ((int)float.Floor(position.X / tileSize), (int)float.Floor(position.Y / tileSize));
}
