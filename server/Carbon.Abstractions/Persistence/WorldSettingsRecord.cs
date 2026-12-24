// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Persistence;

/// <summary>
/// What the terrain of a world grows from, kept in its database from the first boot (ADR-128): the stored chunk deltas,
/// buildings and chests included, fit only the terrain of these values.
/// </summary>
/// <param name="Seed">World generation seed.</param>
/// <param name="Frequency">Macro terrain noise frequency.</param>
/// <param name="TileSize">Tile size in world units.</param>
public sealed record WorldSettingsRecord(ulong Seed, float Frequency, float TileSize);
