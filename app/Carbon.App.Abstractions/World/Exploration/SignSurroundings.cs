// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;

namespace Carbon.App.Abstractions.World.Exploration;

/// <summary>What <see cref="DreadSigns"/> is told about the hero in one frame.</summary>
/// <param name="Region">The region of the underworld the hero stands in.</param>
/// <param name="Hero">Where the hero stands, in world units.</param>
/// <param name="Facing">The way the hero last walked, a unit vector.</param>
/// <param name="TileSize">The size of a tile in world units.</param>
/// <param name="LightRadius">How far the carried light reaches, in world units.</param>
/// <param name="Walking">Whether the hero walks.</param>
/// <param name="InFight">Whether a fight is on.</param>
public readonly record struct SignSurroundings(
    BiomeKind Region,
    Vector2 Hero,
    Vector2 Facing,
    float TileSize,
    float LightRadius,
    bool Walking,
    bool InFight);
