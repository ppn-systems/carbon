// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>Whether the hero fights: how long ago the hero gave a monster a blow or took one from it.</summary>
internal sealed class FightMemory
{
    /// <summary>Seconds after the last blow during which the fight goes on.</summary>
    public const float Seconds = 6f;

    private float _left;

    /// <summary>Lets <paramref name="dt"/> seconds pass.</summary>
    public void Step(float dt) => _left = MathF.Max(0f, _left - dt);

    /// <summary>Forgets the fight, as when the world is left.</summary>
    public void Forget() => _left = 0f;

    /// <summary>
    /// Notes an event: a blow of the hero's on a monster of <paramref name="actors"/>, or one of such a monster's on the
    /// hero. Other people's blows are not the hero's fight. Heals, words and the pulses of
    /// status effects are no blows.
    /// </summary>
    public void Note(in CombatFeedbackEvent ev, IReadOnlyList<RemoteEntityView> actors)
    {
        if (ev.IsHeal || ev.Label is not null || ev.StatusEffectId != 0 || ev.IsExperience)
        {
            return;
        }

        if ((ev.IsLocalAttacker && IsMonster(ev.TargetNetworkId, actors)) ||
            (ev.IsLocalVictim && IsMonster(ev.AttackerNetworkId, actors)))
        {
            _left = Seconds;
        }
    }

    /// <summary>Gets whether a fight is on: a blow a moment ago, or a monster locked.</summary>
    public bool Holds(ulong locked, IReadOnlyList<RemoteEntityView> actors) => _left > 0f || IsMonster(locked, actors);

    private static bool IsMonster(ulong id, IReadOnlyList<RemoteEntityView> actors)
    {
        for (int i = 0; id != 0UL && i < actors.Count; i++)
        {
            if (actors[i].NetworkId == id)
            {
                return actors[i].Kind == EntityKind.Monster;
            }
        }

        return false;
    }
}
