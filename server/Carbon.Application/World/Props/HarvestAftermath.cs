// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Deeds;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Props;

/// <summary>What follows for a character who harvested a prop.</summary>
internal sealed class HarvestAftermath(CharacterPersistenceService persistence, AchievementRecorder achievements)
{
    public void OnHarvestedLocked(PlayerState state)
    {
        persistence.MarkDirty(state, inventoryChanged: false);
        persistence.MarkExchanged(state.SourceCharacter.Id);
        achievements.OnAchievementDeedLocked(state, AchievementDeed.PropHarvested);
    }
}
