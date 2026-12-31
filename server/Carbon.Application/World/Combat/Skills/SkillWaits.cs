// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Players;
using Carbon.Primitives.Time;
using Carbon.Progression.Skills;

namespace Carbon.Application.World.Combat.Skills;

/// <summary>
/// The waits of a skill: its own cooldown and the lock a cast puts on every other action. Called only under the world
/// lock.
/// </summary>
internal sealed class SkillWaits(AbilityCooldowns cooldowns, int tickRate)
{
    private readonly AbilityCooldowns _cooldowns = cooldowns ?? throw new ArgumentNullException(nameof(cooldowns));

    /// <summary>Gets whether neither the lock nor the skill's own cooldown runs.</summary>
    public bool IsReady(PlayerState state, ushort skillId) =>
        _cooldowns.IsReady(state.Entity, AbilityIds.ActionLock) &&
        _cooldowns.IsReady(state.Entity, AbilityIds.SkillBase + skillId);

    public void Start(PlayerState state, ushort skillId, in SkillSpec spec)
    {
        _cooldowns.Start(state.Entity, AbilityIds.SkillBase + skillId, this.Ticks(spec.CooldownSeconds));
        _cooldowns.Start(state.Entity, AbilityIds.ActionLock, this.Ticks(spec.CastLockSeconds));
    }

    private uint Ticks(float seconds) => (uint)Math.Max(1, SimulationTicks.RoundedUp(seconds, tickRate));
}
