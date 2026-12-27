// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Commerce;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using System.Numerics;

namespace Carbon.Application.World.Death;

/// <summary>The gold a death leaves on the ground. Call under the world lock.</summary>
internal sealed class DeathGold(CharacterSaveHolds holds, EconomyService commerce, CharacterProgressionService progression)
{
    /// <returns>The gold dropped.</returns>
    public long DropLocked(PlayerState victim, Vector2 position) =>
        // Gold on the ground while the victim's record is held by a vault commit, or owed by another world, would exist twice.
        holds.IsHeldOrOwedElsewhere(victim.SourceCharacter.Id)
            ? 0L
            : commerce.DropDeathGold(victim, position, progression.Config.StagePower.GetEquivalentStage(victim.Power));
}
