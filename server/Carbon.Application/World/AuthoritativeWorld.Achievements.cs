// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Achievements;
using Carbon.Application.World.Players;
using Carbon.Progression.Achievements;

namespace Carbon.Application.World;

/// <summary>Turns what players do into achievement progress (ADR-108 D2).</summary>
public sealed partial class AuthoritativeWorld
{
    // Set around a build job step, so the completion callback knows whose work finished.
    private PlayerState? _buildingPlayer;

    /// <summary>Gets or sets the achievement ledger shared by every world; <see langword="null"/> turns it off.</summary>
    public AchievementLedger? Achievements { get; set; }

    private void OnPlayerDeedLocked(PlayerState state, PlayerDeed deed, uint subject = 0U, uint amount = 1U)
    {
        _ = subject; // Named for the next listener (quests); achievements only count.
        if (state.IsCreative || this.Achievements is not { } achievements)
        {
            return;
        }

        AchievementCounter counter = deed switch
        {
            PlayerDeed.MonsterKilled => AchievementCounter.MonsterKills,
            PlayerDeed.SpeciesDiscovered => AchievementCounter.SpeciesKinds,
            PlayerDeed.BossDiscovered => AchievementCounter.BossKinds,
            PlayerDeed.BiomeDiscovered => AchievementCounter.Biomes,
            PlayerDeed.ItemDiscovered => AchievementCounter.ItemsSeen,
            PlayerDeed.ItemCrafted => AchievementCounter.Crafted,
            PlayerDeed.FishCaught => AchievementCounter.Fished,
            PlayerDeed.StructureBuilt => AchievementCounter.Built,
            PlayerDeed.PropHarvested => AchievementCounter.Harvested,
            PlayerDeed.ItemEnhanced => AchievementCounter.Enhanced,
            PlayerDeed.GemSocketed => AchievementCounter.Socketed,
            PlayerDeed.TreasureFound => AchievementCounter.Treasures,
            PlayerDeed.BountyClaimed => AchievementCounter.Bounties,
            PlayerDeed.TradeCompleted => AchievementCounter.Trades,
            PlayerDeed.DuelWon => AchievementCounter.DuelsWon,
            PlayerDeed.GuildWarWon => AchievementCounter.WarWins,
            PlayerDeed.DefenceWon => AchievementCounter.DefencesWon,
            _ => throw new ArgumentOutOfRangeException(nameof(deed), deed, null),
        };

        achievements.Add(state.SourceCharacter.Id, counter, amount);
    }
}
