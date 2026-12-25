// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Simulation.ECS;

namespace Carbon.Combat.Attacks;

/// <summary>What an attacker is told to do: which attack, at whom or where, how hard it hits and how well it aims.</summary>
/// <param name="ProfileId">Index of the <see cref="AttackProfile"/> to carry out.</param>
/// <param name="Target">Whom the attack is aimed at and follows; <see cref="Entity.Null"/> to aim at <see cref="Point"/>.</param>
/// <param name="Damage">Damage dealt to each struck target.</param>
/// <param name="TargetLayerMask">Collider layer mask of valid victims.</param>
/// <param name="Accuracy">Share of the right lead on a moving target that the attacker takes: 0 aims where the target is, 1 leads it fully.</param>
public readonly record struct AttackOrder(ushort ProfileId, Entity Target, float Damage, uint TargetLayerMask, float Accuracy)
{
    /// <summary>Gets the point aimed at when there is no target to aim at.</summary>
    public Vector2 Point { get; init; }
}
