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

    private void OnAchievementDeedLocked(PlayerState state, AchievementDeed deed, uint subject = 0U, uint amount = 1U)
    {
        _ = subject; // Named for the next listener (quests); achievements only count.
        if (state.IsCreative || this.IsRiftWorld || this.Achievements is not { } achievements)
        {
            return;
        }

        AchievementCounter counter = deed switch
        {
            AchievementDeed.MonsterKilled => AchievementCounter.MonsterKills,
            AchievementDeed.SpeciesDiscovered => AchievementCounter.SpeciesKinds,
            AchievementDeed.BossDiscovered => AchievementCounter.BossKinds,
            AchievementDeed.BiomeDiscovered => AchievementCounter.Biomes,
            AchievementDeed.ItemDiscovered => AchievementCounter.ItemsSeen,
            AchievementDeed.ItemCrafted => AchievementCounter.Crafted,
            AchievementDeed.FishCaught => AchievementCounter.Fished,
            AchievementDeed.StructureBuilt => AchievementCounter.Built,
            AchievementDeed.PropHarvested => AchievementCounter.Harvested,
            AchievementDeed.ItemEnhanced => AchievementCounter.Enhanced,
            AchievementDeed.GemSocketed => AchievementCounter.Socketed,
            AchievementDeed.TreasureFound => AchievementCounter.Treasures,
            AchievementDeed.BountyClaimed => AchievementCounter.Bounties,
            AchievementDeed.TradeCompleted => AchievementCounter.Trades,
            AchievementDeed.DuelWon => AchievementCounter.DuelsWon,
            AchievementDeed.GuildWarWon => AchievementCounter.WarWins,
            AchievementDeed.DefenceWon => AchievementCounter.DefencesWon,
            _ => throw new ArgumentOutOfRangeException(nameof(deed), deed, null),
        };

        achievements.Add(state.SourceCharacter.Id, counter, amount);
    }
}
