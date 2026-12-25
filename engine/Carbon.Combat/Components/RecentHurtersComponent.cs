// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Combat.Components;

/// <summary>
/// The last players who hurt a monster, the latest first, each named once. It lives and dies with the monster, so a kill
/// by a trap or a pulse still knows whom to credit. Four are kept: a fifth pushes out the one who hurt it longest ago.
/// </summary>
public readonly record struct RecentHurtersComponent(Guid Latest, Guid Second, Guid Third, Guid Fourth)
{
    /// <summary>Gets how many players are remembered at most.</summary>
    public const int Capacity = 4;

    /// <summary>Gets the player at <paramref name="index"/>, 0 the latest; <see cref="Guid.Empty"/> where nobody is.</summary>
    public Guid this[int index] => index switch
    {
        0 => this.Latest,
        1 => this.Second,
        2 => this.Third,
        3 => this.Fourth,
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    /// <summary>Gets the memory with <paramref name="hurter"/> as the latest.</summary>
    public RecentHurtersComponent With(Guid hurter) =>
        hurter == this.Latest ? this :
        hurter == this.Second ? new(hurter, this.Latest, this.Third, this.Fourth) :
        hurter == this.Third ? new(hurter, this.Latest, this.Second, this.Fourth) :
        new(hurter, this.Latest, this.Second, this.Third);
}
