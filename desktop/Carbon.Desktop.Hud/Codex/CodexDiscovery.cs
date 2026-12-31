// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Codex.Bestiary;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>What this character may read in the codex; a creative player reads everything.</summary>
internal static class CodexDiscovery
{
    public static bool Item(IWorldReadModel world, uint itemId) =>
        itemId is > 0U and <= ushort.MaxValue && (world.IsLocalPlayerCreative || world.Codex.View.IsItemDiscovered((ushort)itemId));

    public static bool Biome(IWorldReadModel world, BiomeKind biome) =>
        world.IsLocalPlayerCreative || world.Codex.View.IsBiomeDiscovered(biome);

    /// <summary>The text key of a biome's name; one never entered has none.</summary>
    public static string BiomeNameKey(IWorldReadModel world, BiomeKind biome) =>
        Biome(world, biome) ? CodexBiomeNames.Key(biome) : "codex.unknown_entry";
}
