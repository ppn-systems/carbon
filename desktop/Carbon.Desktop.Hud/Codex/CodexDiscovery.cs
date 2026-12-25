// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>What this character may read in the codex; a creative player reads everything.</summary>
internal static class CodexDiscovery
{
    public static bool Item(IWorldReadModel world, uint itemId) =>
        itemId is > 0U and <= ushort.MaxValue && (world.IsLocalPlayerCreative || world.Codex.IsItemDiscovered((ushort)itemId));

    public static bool Biome(IWorldReadModel world, BiomeKind biome) =>
        world.IsLocalPlayerCreative || world.Codex.IsBiomeDiscovered(biome);
}
