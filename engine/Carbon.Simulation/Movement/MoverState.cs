// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Simulation.ECS.Components;

namespace Carbon.Simulation.Movement;

/// <summary>
/// The part of a mover that one move input reads and changes: a copy, taken from the live components or from a predicted
/// past, that <see cref="MoveInputRule"/> works on.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct MoverState
{
    /// <summary>Gets or sets whether the mover has a collider.</summary>
    public bool HasCollider;

    /// <summary>The collider; a jump takes its footing from it.</summary>
    public Collider2D Collider;

    /// <summary>The jump arc.</summary>
    public JumpComponent Jump;

    /// <summary>Linear velocity in world units per second.</summary>
    public Vector2 Velocity;

    /// <summary>Whether <see cref="Velocity"/> is a boat's.</summary>
    public bool Afloat;
}
