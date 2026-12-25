// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Contracts.Items;
using Carbon.Maps.Building.Defence;

namespace Carbon.Application.World.Defence;

/// <summary>Starts the raid an accepted horn calls (ADR-096 D5). Call under the world lock.</summary>
internal sealed class RaidMuster(
    DefenceGrounds grounds, RaidMarks marks, ICharacterChanges changes, RaidDefenders defenders,
    CharacterProgressionService progression, RaidWaves waves, RaidStatus status)
{
    /// <summary>Puts the battle on the post, brings the first wave and tells who is concerned.</summary>
    public void Start(PlayerState blower, int postX, int postY, ulong ownerId, DefenceRules rules)
    {
        // The highest stage among the entitled players near decides the monster level.
        int level = progression.Config.GetEquivalentStage(defenders.StrongestPower(ownerId, postX, postY, blower.Power));
        DefenceBattle battle = new(postX, postY, ownerId, blower.SourceCharacter.Id, level, rules);
        grounds.Battles.Add(battle);
        marks.Set(postX, postY, DefenceMark.Running(ownerId, blower.SourceCharacter.Id));
        changes.MarkExchanged(blower); // the horn leaves the bag for the mark, so both are saved together
        waves.Spawn(battle);
        status.Push(battle, DefencePhase.Active);
    }
}
