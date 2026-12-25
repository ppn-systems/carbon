// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS;

namespace Carbon.Combat.Statuses;

/// <summary>Who applied an effect and with what.</summary>
/// <param name="Caster">Entity that applied it, or <see cref="Entity.Null"/>.</param>
/// <param name="Source">What applied it.</param>
/// <param name="SourceId">Source detail (monster archetype id), 0 when none.</param>
/// <param name="PulseCap">The most one percent pulse takes from a target with
/// <see cref="StatusEffectBuffer.PercentHealthBase"/>: the damage of the blow that applied the effect.</param>
public readonly record struct StatusOrigin(Entity Caster, StatusSource Source, ushort SourceId, float PulseCap);
