// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using Carbon.Abstractions.Social.Parties;

namespace Carbon.Application.World.Actors;

/// <summary>
/// Who has fought one tameable monster, and how hard. It is a value held in the monster's actor profile, so a fight
/// allocates nothing and there is nothing to clean up. It keeps the <see cref="Capacity"/> hardest hitters.
/// </summary>
internal struct TameClaim : IEquatable<TameClaim>
{
    /// <summary>The number of fighters remembered at once.</summary>
    public const int Capacity = 4;

    private Fighters _fighters;

    /// <summary>Adds <paramref name="damage"/> of <paramref name="character"/>; <paramref name="fresh"/> starts a new fight.</summary>
    public void Record(Guid character, float damage, bool fresh)
    {
        Span<(Guid Character, float Damage)> slots = _fighters;
        if (fresh)
        {
            slots.Clear();
        }

        // Its own slot, else the weakest one (an empty slot holds no damage).
        int weakest = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].Character == character)
            {
                slots[i].Damage += damage;
                return;
            }

            weakest = slots[i].Damage < slots[weakest].Damage ? i : weakest;
        }

        slots[weakest] = (character, damage);
    }

    /// <summary>
    /// Returns whether <paramref name="character"/> has fought it and nobody outside its <paramref name="party"/> dealt more.
    /// </summary>
    public readonly bool Allows(Guid character, ReadOnlySpan<PartyMemberRef> party)
    {
        float own = 0f;
        float most = 0f;
        ReadOnlySpan<(Guid Character, float Damage)> slots = _fighters;
        foreach ((Guid fighter, float damage) in slots)
        {
            own = fighter == character ? damage : own;
            most = IsMember(party, fighter) ? most : MathF.Max(most, damage);
        }

        return own > 0f && own >= most;
    }

    private static bool IsMember(ReadOnlySpan<PartyMemberRef> party, Guid character)
    {
        foreach (PartyMemberRef member in party)
        {
            if (member.CharacterId == character)
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public readonly bool Equals(TameClaim other)
    {
        ReadOnlySpan<(Guid Character, float Damage)> mine = _fighters;
        ReadOnlySpan<(Guid Character, float Damage)> theirs = other._fighters;
        return mine.SequenceEqual(theirs);
    }

    /// <inheritdoc/>
    public override readonly bool Equals(object? obj) => obj is TameClaim other && this.Equals(other);

    /// <inheritdoc/>
    public override readonly int GetHashCode()
    {
        ReadOnlySpan<(Guid Character, float Damage)> slots = _fighters;
        return HashCode.Combine(slots[0], slots[1], slots[2], slots[3]);
    }

    [InlineArray(Capacity)]
    private struct Fighters
    {
        private (Guid Character, float Damage) _first;
    }
}
