// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Combat.Projectiles;

/// <summary>Rolls what a shot may inflict on a body it wounded, the same way for a monster and for an opponent.</summary>
internal sealed class ShotAfflictions(StatusEffectService statusEffects, GameplayEntropy entropy, IWorldClock clock)
{
    public void AfflictLocked(in ProjectileState projectile, Entity target, Entity caster)
    {
        ShotAffliction affliction = projectile.Affliction;
        if (string.IsNullOrEmpty(affliction.EffectKey) ||
            !statusEffects.Catalog.TryGetByKey(affliction.EffectKey, out StatusEffectDefinition definition))
        {
            return;
        }

        DeterministicRandom rng = entropy.KeyAt(clock.CurrentTick).CreateRandom(
            GameplayDomain.StatusProc,
            clock.CurrentTick,
            projectile.OwnerNetworkId,
            ((ulong)(uint)projectile.Entity.Id << 32) | (uint)target.Id);
        if (rng.NextFloat() < affliction.Chance)
        {
            _ = statusEffects.Apply(target, definition, caster, StatusSource.Skill, affliction.SkillId, level: affliction.Level);
        }
    }
}
