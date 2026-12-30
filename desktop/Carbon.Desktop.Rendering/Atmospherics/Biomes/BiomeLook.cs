// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Worlds;

namespace Carbon.Desktop.Rendering.Atmospherics.Biomes;

/// <summary>Which worlds take the look of the land under the hero.</summary>
internal static class BiomeLook
{
    /// <summary>
    /// Gets whether a world has it: towns and dungeons have a light and air of their own, so no biome mood, haze, particles
    /// or flocks.
    /// </summary>
    public static bool Has(WorldKind kind) => kind is not (WorldKind.TownHub or WorldKind.Dungeon);
}
