// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Worlds;

namespace Carbon.Maps.Generators;

/// <summary>Which world lies below the one a new hero starts in, and what it grows from.</summary>
public static class LandBelow
{
    /// <summary>
    /// Gets the settings of the world the first portal of the starter world leads to, for a server of
    /// <paramref name="serverSeed"/>; <see langword="null"/> when the worlds name no such land grown from noise.
    /// </summary>
    public static WorldGenerationConfig? Settings(WorldTemplateCatalog worlds, ulong serverSeed)
    {
        ArgumentNullException.ThrowIfNull(worlds);
        WorldTemplate start = worlds.StarterDefault;
        if (start.Portals.Count == 0
            || !worlds.TryGet(start.Portals[0].TargetWorldId, out WorldTemplate? below)
            || below is null
            || !WorldGeneratorFactory.IsProcedural(below.GeneratorKind))
        {
            return null;
        }

        return new WorldGenerationConfig(below.SeedOn(serverSeed), below.Frequency, below.TileSize);
    }
}
