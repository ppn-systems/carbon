// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>Whether the hero fights: how long ago a blow went to or came from a monster.</summary>
internal sealed class FightMemory
{
    /// <summary>Seconds after the last blow during which the fight goes on.</summary>
    public const float Seconds = 6f;

    private float _left;

    /// <summary>Lets <paramref name="dt"/> seconds pass.</summary>
    public void Step(float dt) => _left = MathF.Max(0f, _left - dt);

    /// <summary>
    /// Notes an event: a blow on the hero, or one on a monster of <paramref name="actors"/>. Heals, words and the pulses of
    /// status effects are no blows.
    /// </summary>
    public void Note(in CombatFeedbackEvent ev, IReadOnlyList<RemoteEntityView> actors)
    {
        if (ev.IsHeal || ev.Label is not null || ev.StatusEffectId != 0 || ev.IsExperience)
        {
            return;
        }

        if (ev.IsLocalVictim || IsMonster(ev.TargetNetworkId, actors))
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
