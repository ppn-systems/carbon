// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Infrastructure.Configuration;

/// <summary>What the terrain is made from. All of it is public: clients mirror the terrain.</summary>
public sealed record WorldTerrain
{
    /// <summary>Gets the world generation seed. It never drives a gameplay roll (ADR-026).</summary>
    public required ulong Seed { get; init; }

    /// <summary>Gets the tile size in world units.</summary>
    public required float TileSize { get; init; }

    /// <summary>Gets the macro terrain frequency.</summary>
    public required float Frequency { get; init; }
}
