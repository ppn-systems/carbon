// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Threat;
using Carbon.Application.World.Core;
using Carbon.Application.World.Pets.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Combat.Damage;
using Carbon.Combat.Statuses;
using Carbon.Creatures.Components;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Damage;

/// <summary>
/// The one way a player's hit lands on monsters. A hit needs line of sight, is mitigated by the monster's Defense, and
/// either aggroes the monster (threat, chase, knockback, pack assist) or kills it; every hit is told to the players
/// around. Called only under the world lock.
/// </summary>
internal sealed class MonsterDamage(
    WorldSimulation simulation,
    IWorldPhysics2D worldPhysics,
    CombatAnnouncer announcer,
    Action<Entity> onMonsterKilled,
    IWorldClock clock,
    EnchantStrikeHooks? enchants = null,
    MonsterDamagedHandler? onMonsterDamaged = null) : IPetStrikes
{
    private readonly WorldSimulation _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
    private readonly IWorldPhysics2D _worldPhysics = worldPhysics ?? throw new ArgumentNullException(nameof(worldPhysics));
    private readonly CombatAnnouncer _announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
    private readonly Action<Entity> _onMonsterKilled = onMonsterKilled ?? throw new ArgumentNullException(nameof(onMonsterKilled));
    private readonly IWorldClock _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly EnchantStrikeHooks? _enchants = enchants;
    private readonly MonsterDamagedHandler? _onMonsterDamaged = onMonsterDamaged;
    private readonly Entity[] _packAggroScratch = new Entity[16];

    /// <summary>
    /// Applies a player's hit of <paramref name="damage"/> to each of <paramref name="targets"/> it can see. Survivors aggro
    /// on the attacker (and alert their pack); killed monsters go through the death door. Returns
    /// whether any target was damaged.
    /// </summary>
    public bool ApplyMonsterHits(
        PlayerState attacker,
        Vector2 attackerPos,
        Vector2 aimDir,
        ReadOnlySpan<Entity> targets,
        float damage,
        bool isCritical,
        float knockbackSpeed,
        bool weaponStrike = false,
        ulong strikerNetworkId = 0UL,
        bool leavesOneHealth = false) =>
        this.ApplyMonsterHits(
            attacker, attackerPos, aimDir, targets, damage, isCritical, knockbackSpeed, default, out _, weaponStrike, strikerNetworkId, leavesOneHealth);

    /// <summary>
    /// Applies a player's hit of <paramref name="damage"/> to each visible, damageable target in <paramref name="targets"/>,
    /// recording the surviving/hit targets written to <paramref name="damagedDestination"/> (<paramref name="damagedCount"/>).
    /// A <paramref name="weaponStrike"/> (melee swing or weapon shot, not a skill) also runs the attacker's weapon enchant
    /// effects (ADR-052). <paramref name="strikerNetworkId"/> is who is seen to hit when it is not the attacker (ADR-104).
    /// A hit that <paramref name="leavesOneHealth"/> never kills, whatever scales it.
    /// </summary>
    public bool ApplyMonsterHits(
        PlayerState attacker,
        Vector2 attackerPos,
        Vector2 aimDir,
        ReadOnlySpan<Entity> targets,
        float damage,
        bool isCritical,
        float knockbackSpeed,
        Span<Entity> damagedDestination,
        out int damagedCount,
        bool weaponStrike = false,
        ulong strikerNetworkId = 0UL,
        bool leavesOneHealth = false)
    {
        bool anyDamaged = false;
        damagedCount = 0;

        // ADR-084 D8: a fighter's strikes, projectiles in flight included, hit nobody but the opponent.
        if (attacker.Bout is not null)
        {
            return false;
        }

        // ADR-036 D9: weakness scales every player hit (melee, skill, projectile) before the monster's armor.
        if (_simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(attacker.Entity, out StatusEffectBuffer? statuses) && statuses is not null)
        {
            damage *= statuses.DamageDealtMultiplier;
        }

        for (int i = 0; i < targets.Length; i++)
        {
            Entity target = targets[i];
            if (!_simulation.Entities.IsAlive(target) ||
                !_simulation.Entities.HasHealth(target) ||
                !_simulation.TryGetNetworkIdentity(target, out NetworkIdentity targetIdentity))
            {
                continue;
            }

            Vector2 targetPos = _simulation.Entities.HasTransform(target) ? _simulation.Entities.GetTransform(target).Position : attackerPos;
            if (!LineOfSight.IsClear(_worldPhysics, attackerPos, targetPos))
            {
                continue;
            }

            EnchantStrikeHooks? enchants = weaponStrike ? _enchants : null;
            float hitDamage = enchants is null ? damage : enchants.ScaleDamage(attacker, target, targetIdentity.NetworkId, damage);

            // One damage rule for every path (audit DOM-1): invulnerable targets refuse the hit, monster armor mitigates it.
            if (!CombatDamage.TryResolve(_simulation, target, hitDamage, default(ArmorDamageMitigation), out float dealt))
            {
                continue;
            }

            HealthComponent hp = _simulation.Entities.GetHealth(target);
            if (leavesOneHealth)
            {
                dealt = MathF.Min(dealt, hp.Current - 1f);
                if (dealt <= 0f)
                {
                    continue; // a hit that can take nothing is no hit: nobody is told of it and nobody wakes
                }
            }

            anyDamaged = true;
            // Dealing damage is combat too: it pauses out-of-combat regeneration like taking a hit does.
            attacker.LastCombatDamageTick = _clock.CurrentTick;
            float effectiveDamage = MathF.Max(0f, hp.Current - MathF.Max(0f, hp.Current - dealt));
            float remaining = MathF.Max(leavesOneHealth ? 1f : 0f, hp.Current - dealt); // exactly one, whatever the rounding
            bool killed = remaining <= 0f;

            _simulation.Entities.SetHealth(target, new HealthComponent(remaining, hp.Max));
            _simulation.MarkDirty(target, EntityDirtyMask.Health);
            _ = _simulation.Entities.RemoveComponent<Dormant>(target); // a hit wakes a resting monster at once (ADR-118 D10)
            if (_simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(target, out StatusEffectBuffer? struck) && struck is not null)
            {
                struck.LastBlow = dealt;
            }

            enchants?.OnHit(attacker, target, targetIdentity.NetworkId, effectiveDamage, killed);
            _onMonsterDamaged?.Invoke(attacker, targetIdentity.NetworkId, effectiveDamage, killed);

            if (!killed)
            {
                if (damagedCount < damagedDestination.Length)
                {
                    damagedDestination[damagedCount++] = target;
                }

                BlowResponse.Struck(_simulation, target, attacker.Entity, dealt, WorldLayers.Monster, _packAggroScratch);

                if (_simulation.Entities.HasVelocity(target) && knockbackSpeed > 0f)
                {
                    // The AI sets velocity every tick, so the push is held by KnockbackSystem, not written here.
                    _simulation.Entities.SetComponent(target, new KnockbackComponent(aimDir * knockbackSpeed, KnockbackComponent.DurationTicks));
                }
            }
            else
            {
                _onMonsterKilled(target);
            }

            _announcer.QueueCombatHit(targetPos, strikerNetworkId != 0UL ? strikerNetworkId : attacker.Session.PlayerNetworkId, targetIdentity.NetworkId, dealt, remaining, isCritical, killed);
        }

        return anyDamaged;
    }
}
