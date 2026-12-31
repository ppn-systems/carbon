// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Landmarks;

namespace Carbon.Application.World.Caverns;

/// <summary>The cave entrances of each terrain a server hosts, by what makes the terrain.</summary>
internal sealed class CaveEntranceBook
{
    private readonly Dictionary<(ulong Seed, float Frequency, float TileSize), CaveEntranceResolver> _byTerrain = [];

    /// <summary>Keeps the entrances of a terrain, unless it has them already.</summary>
    public void Offer(ulong seed, float frequency, float tileSize, CaveEntranceResolver entrances) =>
        _ = _byTerrain.TryAdd((seed, frequency, tileSize), entrances);

    /// <summary>Gets the entrances of a terrain, or <see langword="null"/> when no world above it was built.</summary>
    public CaveEntranceResolver? Find(ulong seed, float frequency, float tileSize) =>
        _byTerrain.GetValueOrDefault((seed, frequency, tileSize));
}
