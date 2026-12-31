// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Abstractions.World.Activities.Runs;

/// <summary>Where the accepted quest's goal is in this world.</summary>
/// <param name="TileX">Tile X.</param>
/// <param name="TileY">Tile Y.</param>
/// <param name="Kind">What the mark stands for.</param>
/// <param name="Biome">The biome of an <see cref="QuestMarkerKind.Area"/>.</param>
public readonly record struct QuestMarker(int TileX, int TileY, QuestMarkerKind Kind, BiomeKind Biome = default)
{
    /// <summary>How far around its tile an <see cref="QuestMarkerKind.Area"/> reaches, in tiles.</summary>
    public const float AreaRadiusTiles = 24f;
}
