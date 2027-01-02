// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Achievements;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Progression.Achievements;

namespace Carbon.Application.World.Deeds;

/// <summary>Turns what players do into achievement progress (ADR-108 D2). Nothing done in a rift or in creative mode counts.</summary>
internal sealed class AchievementRecorder : IStoryEnd
{
    // The gloam stalker (ADR-231), the one kill that is counted by itself beside every other.
    private const uint GloamStalkerArchetype = 155U;

    private readonly bool _isRiftWorld;
    private readonly Late<AchievementLedger> _ledger;

    public AchievementRecorder(bool isRiftWorld, Late<AchievementLedger> ledger)
    {
        _isRiftWorld = isRiftWorld;
        _ledger = ledger;
    }

    /// <summary>Gets the achievement ledger shared by every world; <see langword="null"/> turns it off.</summary>
    public AchievementLedger? Ledger => _ledger.OrNull;

    /// <summary>Remembers who plays in Creative Mode, so their deeds do not count. Call under the world lock.</summary>
    public void SetCreative(Guid characterId, bool creative) => this.Ledger?.SetCreative(characterId, creative);

    /// <inheritdoc/>
    public void OnStoryEndedLocked(PlayerState state, byte answer) =>
        this.OnAchievementDeedLocked(state, AchievementDeed.StoryEnded, answer);

    public void OnAchievementDeedLocked(PlayerState state, AchievementDeed deed, uint subject = 0U, uint amount = 1U)
    {
        if (state.IsCreative || _isRiftWorld || this.Ledger is not { } achievements)
        {
            return;
        }

        AchievementCounter? counter = deed switch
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
            AchievementDeed.WorldBossWon => AchievementCounter.WorldBossWins,
            AchievementDeed.WentBelow => AchievementCounter.Descents,
            AchievementDeed.StoryEnded => subject == 1U ? AchievementCounter.FireKept : AchievementCounter.FireReturned,
            // Recorded for a quest or an achievement to come (ADR-205 D6); nothing counts it yet.
            AchievementDeed.OutpostFreed => null,
            _ => throw new ArgumentOutOfRangeException(nameof(deed), deed, null),
        };

        if (deed == AchievementDeed.MonsterKilled && subject == GloamStalkerArchetype)
        {
            achievements.Add(state.SourceCharacter.Id, AchievementCounter.StalkersSlain, amount);
        }

        if (counter is { } counted)
        {
            achievements.Add(state.SourceCharacter.Id, counted, amount);
        }

        // The regions of the underworld are counted again from the lands the codex holds, so none counts twice.
        if (deed == AchievementDeed.BiomeDiscovered)
        {
            achievements.Reach(
                state.SourceCharacter.Id, AchievementCounter.DeepRegions, StoredAchievementHistory.DeepRegionsIn(state.Codex.DiscoveredBiomeMask));
        }
    }
}
