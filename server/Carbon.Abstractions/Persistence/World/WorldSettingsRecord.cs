// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Persistence.World;

/// <summary>
/// What the terrain of one world grows from, kept in its database from the first boot (ADR-175 D1): the stored chunk
/// deltas, buildings and chests included, fit only the terrain of these values.
/// </summary>
/// <param name="WorldId">The world.</param>
/// <param name="Seed">World generation seed.</param>
/// <param name="Frequency">Macro terrain noise frequency.</param>
/// <param name="TileSize">Tile size in world units.</param>
/// <param name="Generator">The terrain generator of the world.</param>
/// <param name="GeneratorVersion">The version of the generation code: changes stored under another one are not applied.</param>
public sealed record WorldSettingsRecord(
    string WorldId, ulong Seed, float Frequency, float TileSize, string Generator, ushort GeneratorVersion);
