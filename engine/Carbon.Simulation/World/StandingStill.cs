// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Simulation.World;

/// <summary>
/// The rule of an act that needs its actor to stay where it began and unhurt: a dig, a cast. Broken by a move of more
/// than <see cref="Drift"/> from the start, or by any health lost since it was last seen.
/// </summary>
public struct StandingStill
{
    /// <summary>World units an actor may be nudged before it counts as moving.</summary>
    public const float Drift = 2f;

    private float _health;

    /// <summary>Starts the watch where the actor stands, with the health it has.</summary>
    public StandingStill(Vector2 origin, float health)
    {
        this.Origin = origin;
        _health = health;
    }

    /// <summary>Gets where the act began.</summary>
    public Vector2 Origin { get; }

    /// <summary>Whether the actor moved too far or lost health since the last <see cref="See"/>.</summary>
    public readonly bool IsBroken(Vector2 position, float health) =>
        health < _health || Vector2.DistanceSquared(position, this.Origin) > Drift * Drift;

    /// <summary>Takes the health the actor has now, so that a later loss is told from healing that came before it.</summary>
    public void See(float health) => _health = health;
}
