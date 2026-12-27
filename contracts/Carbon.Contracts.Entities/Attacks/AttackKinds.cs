// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Contracts.Entities.Attacks;

/// <summary>What follows from the <see cref="AttackKind"/> of an attack and the shape it is announced with.</summary>
public static class AttackKinds
{
    /// <summary>Whether the blow is a slam: a close blow that strikes all round (ADR-158).</summary>
    public static bool IsSlam(this AttackKind kind, float halfAngleRadians) =>
        kind == AttackKind.Melee && halfAngleRadians >= MathF.PI - 0.01f;
}
