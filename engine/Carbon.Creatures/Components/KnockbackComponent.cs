// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Creatures.Components;

/// <summary>
/// A push a hit gave a monster, applied by <see cref="Systems.KnockbackSystem"/>. Server only: nothing replicates it.
/// </summary>
/// <param name="Velocity">The full configured push, before the rank of the monster reduces it.</param>
/// <param name="TicksRemaining">Ticks the push still moves the monster.</param>
public readonly record struct KnockbackComponent(Vector2 Velocity, ushort TicksRemaining)
{
    /// <summary>How many ticks a hit pushes.</summary>
    public const ushort DurationTicks = 5;
}
