// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Combat.Damage;

/// <summary>Strikes every player of the other side that a blow reaches. Called only under the world lock.</summary>
internal sealed class DuelBlows(StrikeTargets targets, BoutStrike strike)
{
    private readonly StrikeTargets _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly BoutStrike _strike = strike ?? throw new ArgumentNullException(nameof(strike));
    private readonly Entity[] _struck = new Entity[32];

    /// <summary>Returns those who were hurt, in a buffer that holds until the next blow.</summary>
    public ReadOnlySpan<Entity> Strike(
        PlayerState state,
        Vector2 origin,
        Vector2 aimDir,
        float radius,
        float halfAngle,
        float damage,
        bool isCritical,
        float knockbackSpeed,
        bool weaponStrike,
        DamageKind kind)
    {
        BoutFighter bout = state.Bout!;
        ReadOnlySpan<Entity> inArc = _targets.PlayersInArc(state, origin, aimDir, radius, halfAngle);
        int struck = 0;

        // The finishing blow ends the duel: nobody is struck after it.
        for (int i = 0; ReferenceEquals(state.Bout, bout) && i < bout.OpponentCount; i++)
        {
            PlayerState opponent = bout.OpponentAt(i);
            Entity entity = opponent.Entity;
            if (_targets.IsReached(state, opponent, origin, radius, inArc) &&
                _strike.StrikeOpponentLocked(state, opponent, origin, aimDir, damage, isCritical, knockbackSpeed, weaponStrike, kind))
            {
                _struck[struck++] = entity;
            }
        }

        return _struck.AsSpan(0, struck);
    }
}
