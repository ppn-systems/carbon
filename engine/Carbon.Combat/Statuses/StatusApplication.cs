// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.Statuses.Config;
using Carbon.Simulation.ECS;

namespace Carbon.Combat.Statuses;

/// <summary>One application of an effect to a body, as <see cref="StatusApplicationRule"/> takes it.</summary>
/// <param name="Definition">The effect.</param>
/// <param name="Caster">Entity that applies it, or <see cref="Entity.Null"/>.</param>
/// <param name="Source">What applies it.</param>
/// <param name="SourceId">Source detail (monster archetype id), 0 when none.</param>
/// <param name="DurationSeconds">Duration override; non-positive uses the definition's duration.</param>
/// <param name="Stacks">Initial stacks, clamped to the cap.</param>
/// <param name="Level">Level (amplifier), clamped to <c>[1, maxLevel]</c>.</param>
public readonly record struct StatusApplication(
    StatusEffectDefinition Definition,
    Entity Caster,
    StatusSource Source,
    ushort SourceId,
    float DurationSeconds = 0f,
    byte Stacks = 1,
    byte Level = 1)
{
    /// <summary>Gets the running effect this application starts.</summary>
    /// <param name="tickRate">Simulation ticks per second.</param>
    /// <param name="pulseCap">The most one percent pulse takes (ADR-102).</param>
    public ActiveStatusEffect ToEffect(ushort tickRate, float pulseCap)
    {
        StatusEffectDefinition definition = this.Definition;
        uint duration = StatusTimer.ToTicks(this.DurationSeconds > 0f ? this.DurationSeconds : definition.DurationSeconds, tickRate);
        return new ActiveStatusEffect(
            definition.Id,
            definition.Stacking,
            definition.MaxStacks,
            definition.ValuesAt(this.Level, tickRate),
            new StatusOrigin(this.Caster, this.Source, this.SourceId, pulseCap),
            new StatusTimer(duration, duration, 0U),
            Math.Clamp(this.Stacks, (byte)1, definition.MaxStacks));
    }
}
