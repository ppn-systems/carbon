// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Creatures.Spawning;

namespace Carbon.Creatures;

/// <summary>The ground creatures spawn on.</summary>
/// <param name="Surface">Spawn surface (walkability and biome).</param>
/// <param name="WorldOrigin">World origin, the first player spawn point.</param>
public readonly record struct SpawnGround(ISpawnSurface Surface, Vector2 WorldOrigin);
