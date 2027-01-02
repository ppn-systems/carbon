// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.Maps.Biomes;

namespace Carbon.App.Hud.Activities.Quests.Presentation;

/// <summary>The words beside a quest mark, formatted only when the mark or the language changes.</summary>
internal sealed class QuestMarkText
{
    private static readonly string[] s_biomeKeys = BuildBiomeKeys();

    private readonly CachedText _area = new();
    private readonly CachedText _near = new();

    /// <summary>Names what <paramref name="marker"/> stands for.</summary>
    /// <param name="marker">The mark.</param>
    /// <param name="village">The known village it lies near; only an area, a cave or a village says so.</param>
    public string Describe(in QuestMarker marker, string? village = null)
    {
        string what = marker.Kind switch
        {
            QuestMarkerKind.Area => _area.Format("world_map.quest_area", new TextArg("biome", GameText.Get(s_biomeKeys[(int)marker.Biome]))),
            QuestMarkerKind.Cave => GameText.Get("world_map.quest_cave"),
            QuestMarkerKind.Portal => GameText.Get("world_map.quest_portal"),
            QuestMarkerKind.Npc => GameText.Get("world_map.quest_npc"),
            QuestMarkerKind.Village => GameText.Get("world_map.quest_village"),
            _ => string.Empty,
        };
        return village is not null && marker.Kind is QuestMarkerKind.Area or QuestMarkerKind.Cave or QuestMarkerKind.Village
            ? _near.Format("village_place.beside", new TextArg("place", what), new TextArg("village", village))
            : what;
    }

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
