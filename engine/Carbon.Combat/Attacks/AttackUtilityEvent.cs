// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS;

namespace Carbon.Combat.Attacks;

/// <summary>
/// Published by <see cref="AttackSystem"/> on the first active tick when a creature attack includes
/// a self-heal or minion summon effect handled by the host (ADR-048).
/// </summary>
public readonly record struct AttackUtilityEvent(
    Entity Attacker,
    ushort ProfileId,
    float SelfHealFraction,
    byte SummonCount);
