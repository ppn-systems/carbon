// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Skills;

/// <summary>A skill cast on the caster: the heal, the stamina back and the effects. Called only under the world lock.</summary>
internal sealed class SelfCast(WorldSimulation simulation, CombatAnnouncer announcer, SkillStatusService statuses)
{
    private readonly WorldSimulation _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
    private readonly CombatAnnouncer _announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
    private readonly SkillStatusService _statuses = statuses ?? throw new ArgumentNullException(nameof(statuses));

    public void Apply(PlayerState state, SkillDefinition skill, in SkillSpec spec, Vector2 origin)
    {
        if (_simulation.Entities.HasHealth(state.Entity))
        {
            HealthComponent health = _simulation.Entities.GetHealth(state.Entity);
            float heal = spec.SelfHealRatio > 0f ? MathF.Max(12f, health.Max * spec.SelfHealRatio) : 0f;
            if (heal > 0f)
            {
                HealthComponent healed = HealthMath.Heal(in health, heal);
                _simulation.Entities.SetHealth(state.Entity, in healed);
                _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
                _announcer.QueueCombatHit(origin, state.Session.PlayerNetworkId, state.Session.PlayerNetworkId, -heal, healed.Current, false, false);
            }

            float stamina = spec.ComputeStaminaRestore(state.Stats.MaxStamina);
            if (stamina > 0f)
            {
                _ = state.RestoreStamina(stamina);
            }
        }

        _statuses.ApplySelf(state, skill, in spec);
    }
}
