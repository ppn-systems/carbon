// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;

namespace Carbon.Application.World.Props;

/// <summary>What follows for a character who harvested a prop.</summary>
internal sealed class HarvestAftermath(
    CharacterExchanges exchanges, AchievementRecorder achievements, PowerAwardService power, CharacterChanges changes)
{
    // What a felled prop drops reaches the bag, so the bag is saved together with the chunk that no longer holds the prop.
    public void OnBagFilledLocked(PlayerState state)
    {
        state.MarkDirty(inventoryChanged: false);
        exchanges.MarkExchanged(state.SourceCharacter.Id);
    }

    public void OnHarvestedLocked(PlayerState state) => achievements.OnAchievementDeedLocked(state, AchievementDeed.PropHarvested);

    public void GrantLocked(PlayerState state, uint experience)
    {
        power.Grant(state, experience);
        changes.MarkDirty(state, inventoryChanged: false);
    }
}
