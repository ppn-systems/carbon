// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Items.Definitions;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Actions;

/// <summary>
/// What a consumable does to the one who takes it: a potion drunk and a meal finished give the same restores, cleansing
/// and effect. Runs inside the world tick lock.
/// </summary>
internal sealed class ConsumableEffects
{
    private readonly WorldSimulation _simulation;
    private readonly CombatService _combat;
    private readonly StatusEffectService? _statusEffects;

    /// <summary>Initializes a new instance of the <see cref="ConsumableEffects"/> class.</summary>
    public ConsumableEffects(WorldSimulation simulation, CombatService combat, StatusEffectService? statusEffects = null)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _combat = combat ?? throw new ArgumentNullException(nameof(combat));
        _statusEffects = statusEffects;
    }

    /// <summary>
    /// What a potion drunk or a meal finished gives: the restores, then the cleansing and the effect of the item. Returns
    /// false when the item had nothing to give.
    /// </summary>
    public bool Apply(PlayerState state, ItemArchetype def, float restoreScale = 1f)
    {
        bool restored = this.Restore(state, def, restoreScale);
        bool hasStatusGrant = !string.IsNullOrEmpty(def.GrantsStatusEffect);
        bool hasCleanses = def.CleansesStatusEffects.Count > 0;
        if (_statusEffects is not null)
        {
            for (int i = 0; i < def.CleansesStatusEffects.Count; i++)
            {
                _ = _statusEffects.RemoveByKey(state.Entity, def.CleansesStatusEffects[i]);
            }

            if (hasStatusGrant)
            {
                byte level = (byte)Math.Clamp(def.GrantsStatusLevel, 1, byte.MaxValue);
                _ = _statusEffects.Apply(
                    state.Entity,
                    def.GrantsStatusEffect!,
                    StatusSource.Food,
                    (ushort)def.Id,
                    def.GrantsStatusDurationSeconds,
                    level);
            }
        }

        return restored || hasStatusGrant || hasCleanses;
    }

    /// <summary>Applies a consumable's HP/MP/stamina restores; returns false when nothing could be restored.</summary>
    private bool Restore(PlayerState state, ItemArchetype def, float restoreScale = 1f)
    {
        bool used = false;
        float combatTextAmount = 0f;
        float resultingHealth = 0f;
        float scale = restoreScale > 0f ? restoreScale : 1f;

        if (def.HealHealth > 0f && _simulation.Entities.HasHealth(state.Entity))
        {
            HealthComponent currentHp = _simulation.Entities.GetHealth(state.Entity);
            if (currentHp.Current < currentHp.Max)
            {
                float heal = def.HealHealth * scale;
                HealthComponent healed = HealthMath.Heal(in currentHp, heal);
                _simulation.Entities.SetHealth(state.Entity, in healed);
                _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
                combatTextAmount = -heal;
                resultingHealth = healed.Current;
                used = true;
            }
        }

        if (state.RestoreMana(def.RestoreMana * scale))
        {
            used = true;
        }

        if (state.RestoreStamina(def.RestoreStamina * scale))
        {
            used = true;
        }

        if (!used)
        {
            return false;
        }

        if (combatTextAmount < 0f && _simulation.Entities.HasTransform(state.Entity))
        {
            _combat.QueueCombatHit(
                _simulation.Entities.GetTransform(state.Entity).Position,
                state.Session.PlayerNetworkId,
                state.Session.PlayerNetworkId,
                combatTextAmount,
                resultingHealth,
                isCritical: false,
                isKilled: false);
        }

        return true;
    }
}
