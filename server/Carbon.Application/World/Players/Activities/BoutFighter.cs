// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence.Identity;
using Carbon.Combat.Statuses;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Players.Activities;

/// <summary>
/// A player held in a bout against other players, a duel (ADR-084) or a guild war (ADR-097): nobody dies, nothing wears
/// or is used up, and only the values from before the bout are ever saved.
/// </summary>
internal abstract class BoutFighter(PlayerState state)
{
    /// <summary>Gets the fighter.</summary>
    public PlayerState State { get; } = state;

    /// <summary>Gets whether the fighter can strike and be struck right now.</summary>
    public abstract bool IsFighting { get; }

    /// <summary>Gets whether the fighter may not move.</summary>
    public abstract bool IsImmobile { get; }

    /// <summary>Gets whether the fight keeps the bag shut for as long as the player is in it.</summary>
    public virtual bool HoldsBag => false;

    /// <summary>Gets the id that ties projectiles to this bout (never 0).</summary>
    public abstract uint BoutId { get; }

    /// <summary>Gets how many players are on the other side.</summary>
    public abstract int OpponentCount { get; }

    /// <summary>Gets a player of the other side.</summary>
    public abstract PlayerState OpponentAt(int index);

    /// <summary>Gets whether <paramref name="entity"/> is a player of the other side.</summary>
    public bool IsOpponent(Entity entity)
    {
        for (int i = 0; i < this.OpponentCount; i++)
        {
            if (this.OpponentAt(i).Entity == entity)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Puts the values from before the bout over a record about to be saved.</summary>
    public abstract CharacterRecord ApplyHeld(CharacterRecord record, StatusSaveCodec savedStatuses);
}
