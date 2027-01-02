// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Frozen;
using System.Collections.Generic;
using Carbon.App.Abstractions.Localization;
using Carbon.Progression.Achievements;

namespace Carbon.App.Hud.Codex;

/// <summary>Localized achievement and title texts. They build a key, so a widget keeps the result while the id is the same.</summary>
internal static class AchievementText
{
    // The target frame asks every frame, so a shipped title's key is built once.
    private static readonly FrozenDictionary<string, string> s_titleKeys = BuildTitleKeys();

    public static string Name(string achievementId) => GameText.Get("achievement." + achievementId);

    public static string Title(string titleId) =>
        GameText.Get(s_titleKeys.TryGetValue(titleId, out string? key) ? key : "title." + titleId);

    /// <summary>The lower_snake name of a counter in <c>achievement.counter.*</c> keys.</summary>
    public static string CounterKey(AchievementCounter counter) => counter switch
    {
        AchievementCounter.MonsterKills => "monster_kills",
        AchievementCounter.BossKinds => "boss_kinds",
        AchievementCounter.SpeciesKinds => "species_kinds",
        AchievementCounter.Biomes => "biomes",
        AchievementCounter.ItemsSeen => "items_seen",
        AchievementCounter.PowerStage => "power_stage",
        AchievementCounter.TowerFloor => "tower_floor",
        AchievementCounter.Treasures => "treasures",
        AchievementCounter.Crafted => "crafted",
        AchievementCounter.Built => "built",
        AchievementCounter.Enhanced => "enhanced",
        AchievementCounter.Socketed => "socketed",
        AchievementCounter.Fished => "fished",
        AchievementCounter.Harvested => "harvested",
        AchievementCounter.Bounties => "bounties",
        AchievementCounter.Friends => "friends",
        AchievementCounter.GuildJoined => "guild_joined",
        AchievementCounter.Trades => "trades",
        AchievementCounter.WarWins => "war_wins",
        AchievementCounter.DuelsWon => "duels_won",
        AchievementCounter.DefencesWon => "defences_won",
        AchievementCounter.RiftTier => "rift_tier",
        AchievementCounter.WorldBossWins => "world_boss_wins",
        AchievementCounter.FireKept => "fire_kept",
        AchievementCounter.FireReturned => "fire_returned",
        AchievementCounter.Descents => "descents",
        AchievementCounter.DeepRegions => "deep_regions",
        AchievementCounter.StalkersSlain => "stalkers_slain",
        _ => "monster_kills",
    };

    private static FrozenDictionary<string, string> BuildTitleKeys()
    {
        Dictionary<string, string> keys = [];
        foreach (AchievementDefinition definition in AchievementCatalog.Embedded.Achievements)
        {
            if (definition.Title.Length > 0)
            {
                keys[definition.Title] = "title." + definition.Title;
            }
        }

        return keys.ToFrozenDictionary();
    }
}
