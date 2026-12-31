// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Codex.Bestiary;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>What this character may read in the codex; a creative player reads everything.</summary>
internal static class CodexDiscovery
{
    public static bool Item(IWorldCombatView combat, ICodexSession codex, uint itemId) =>
        itemId is > 0U and <= ushort.MaxValue && (combat.IsLocalPlayerCreative || codex.View.IsItemDiscovered((ushort)itemId));

    public static bool Biome(IWorldCombatView combat, ICodexSession codex, BiomeKind biome) =>
        combat.IsLocalPlayerCreative || codex.View.IsBiomeDiscovered(biome);

    /// <summary>The text key of a biome's name; one never entered has none.</summary>
    public static string BiomeNameKey(IWorldCombatView combat, ICodexSession codex, BiomeKind biome) =>
        Biome(combat, codex, biome) ? CodexBiomeNames.Key(biome) : "codex.unknown_entry";
}
