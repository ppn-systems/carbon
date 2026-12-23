// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Application.World.Pets;

/// <summary>Who has fought one tameable monster, and how hard; it lives and dies with the monster's actor profile.</summary>
internal sealed class TameClaim
{
    private readonly List<(Guid Character, float Damage)> _fighters = new(2);

    /// <summary>Adds <paramref name="damage"/> of <paramref name="character"/>; <paramref name="fresh"/> starts a new fight.</summary>
    public void Record(Guid character, float damage, bool fresh)
    {
        if (fresh)
        {
            _fighters.Clear();
        }

        for (int i = 0; i < _fighters.Count; i++)
        {
            if (_fighters[i].Character == character)
            {
                _fighters[i] = (character, _fighters[i].Damage + damage);
                return;
            }
        }

        _fighters.Add((character, damage));
    }

    /// <summary>Returns whether <paramref name="character"/> has fought it and nobody else dealt more.</summary>
    public bool Allows(Guid character)
    {
        float own = 0f;
        float most = 0f;
        for (int i = 0; i < _fighters.Count; i++)
        {
            (Guid fighter, float damage) = _fighters[i];
            own = fighter == character ? damage : own;
            most = MathF.Max(most, damage);
        }

        return own > 0f && own >= most;
    }
}
