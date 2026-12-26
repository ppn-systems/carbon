// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>
/// The five ways a monster strikes (ADR-158), each with a pose and a zone of its own: what a player reads to know where
/// the blow will land.
/// </summary>
public enum BlowWay : byte
{
    /// <summary>A blow of the body to one side: the wedge before it.</summary>
    Swing = 0,

    /// <summary>A blow of the body all round: the circle around it.</summary>
    Slam = 1,

    /// <summary>A shot or a fan of shots: its lines.</summary>
    Shot = 2,

    /// <summary>A spell: the marked ground, or the cone from the caster.</summary>
    Spell = 3,

    /// <summary>A leap: the circle where it lands.</summary>
    Leap = 4,
}
