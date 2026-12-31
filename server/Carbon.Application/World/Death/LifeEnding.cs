// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Ports;

namespace Carbon.Application.World.Death;

/// <summary>
/// What a death leaves behind for the character. In a world of one life the end is stored before anything else happens to
/// the fallen, so no death is told that a killed process could take back (ADR-202 D10).
/// </summary>
/// <param name="oneLife">Where a life's end is written; <see langword="null"/> in a world where death is not the end.</param>
/// <param name="today">The day of the world, from 1.</param>
/// <param name="characters">What queues the character for the next save.</param>
/// <param name="spectators">Who only looks on from now on.</param>
/// <param name="afterLifeEnded">Optional callback invoked after a one-life death is stored.</param>
internal sealed class LifeEnding(
    CharacterStore? oneLife,
    Func<int> today,
    ICharacterChanges characters,
    Spectators spectators,
    Func<LifeEnd, Task>? afterLifeEnded = null)
{
    /// <summary>
    /// Stores the end of the victim's life, and returns only once it is stored. The tick waits: nothing of the death has
    /// left the world yet. A store that fails stops the world there.
    /// </summary>
    public void EndLocked(PlayerState victim)
    {
        if (oneLife is null)
        {
            return;
        }

        CharacterRecord character = victim.SourceCharacter;
        LifeEnd life = new(character.Id, character.AccountId, today(), victim.Power);
        oneLife.EndLifeAsync(life).GetAwaiter().GetResult();
        if (afterLifeEnded is not null)
        {
            afterLifeEnded(life).GetAwaiter().GetResult();
        }

        victim.SourceCharacter = character with { LifeEndedOnDay = life.Day, CurrentHealth = 0f };
    }

    /// <summary>Saves the fallen with the next save, and leaves one whose life ended looking on.</summary>
    public void RecordLocked(PlayerState victim)
    {
        characters.MarkDirty(victim, inventoryChanged: false);
        if (victim.IsSpectator)
        {
            spectators.EnterLocked(victim);
        }
    }
}
