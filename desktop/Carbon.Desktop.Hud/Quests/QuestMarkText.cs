// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Hud.Quests;

/// <summary>The words beside a quest mark, formatted only when the mark or the language changes.</summary>
internal sealed class QuestMarkText
{
    private static readonly string[] s_biomeKeys = BuildBiomeKeys();

    private readonly CachedText _area = new();

    /// <summary>Names what <paramref name="marker"/> stands for.</summary>
    public string Describe(in QuestMarker marker) => marker.Kind switch
    {
        QuestMarkerKind.Area => _area.Format("world_map.quest_area", new TextArg("biome", GameText.Get(s_biomeKeys[(int)marker.Biome]))),
        QuestMarkerKind.Cave => GameText.Get("world_map.quest_cave"),
        QuestMarkerKind.Portal => GameText.Get("world_map.quest_portal"),
        QuestMarkerKind.Npc => GameText.Get("world_map.quest_npc"),
        _ => string.Empty,
    };

    private static string[] BuildBiomeKeys()
    {
        BiomeKind[] biomes = Enum.GetValues<BiomeKind>();
        int highest = 0;
        for (int i = 0; i < biomes.Length; i++)
        {
            highest = Math.Max(highest, (int)biomes[i]);
        }

        string[] keys = new string[highest + 1];
        for (int i = 0; i < biomes.Length; i++)
        {
            keys[(int)biomes[i]] = GameText.BiomeKey(biomes[i]);
        }

        return keys;
    }
}
