// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Tactics;
using Carbon.AI.Threat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Combat.Damage;
using Carbon.Combat.Statuses;
using Carbon.Creatures.Components;
using Carbon.Progression.Characters;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Application.World.Replication.Messages;

namespace Carbon.Application.World.Combat;

/// <summary>
/// Player-versus-monster hit resolution and combat broadcasts (audit SOLID-1, extracted from
/// <see cref="AuthoritativeWorld"/>). A hit needs line of sight, is mitigated by the monster's Defense, and either
/// aggroes the monster (threat, chase, knockback, pack assist) or kills it; every hit is broadcast as a
/// <c>CombatHit</c> to nearby players. Called only under the world lock.
/// </summary>
internal sealed class CombatService
{
    private readonly WorldSimulation _simulation;
    private readonly IWorldPhysics2D _worldPhysics;
    private readonly uint _monsterLayer;
    private readonly OutboundTickBuffer _outbound;
    private readonly Action<Vector2, List<ulong>> _collectNearbyConnections;
    private readonly MonsterKilledHandler _onMonsterKilled;
    private readonly MonsterDamagedHandler? _onMonsterDamaged;
    private readonly IWorldClock _clock;
    private readonly EnchantStrikeHooks? _enchants;
    private readonly List<ulong> _recipients = new(64);
    private readonly Entity[] _packAggroScratch = new Entity[16];

    /// <summary>Initializes a new instance of the <see cref="CombatService"/> class.</summary>
    public CombatService(
        WorldSimulation simulation,
        IWorldPhysics2D worldPhysics,
        uint monsterLayer,
        OutboundTickBuffer outbound,
        Action<Vector2, List<ulong>> collectNearbyConnections,
        MonsterKilledHandler onMonsterKilled,
        IWorldClock clock,
        EnchantStrikeHooks? enchants = null,
        MonsterDamagedHandler? onMonsterDamaged = null)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _worldPhysics = worldPhysics ?? throw new ArgumentNullException(nameof(worldPhysics));
        _monsterLayer = monsterLayer;
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _collectNearbyConnections = collectNearbyConnections ?? throw new ArgumentNullException(nameof(collectNearbyConnections));
        _onMonsterKilled = onMonsterKilled ?? throw new ArgumentNullException(nameof(onMonsterKilled));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _enchants = enchants;
        _onMonsterDamaged = onMonsterDamaged;
    }

    /// <summary>
    /// Rolls a critical hit from <paramref name="critChance"/>: a keyed PRF of the secret roll key, the tick, the attacker
    /// and its nonce (ADR-026), so a client that knows the world seed, the tick and its nonce cannot predict it.
    /// </summary>
    /// <param name="critChance">Crit probability.</param>
    /// <param name="key">Secret roll key of the tick's epoch.</param>
    /// <param name="tick">Simulation tick.</param>
    /// <param name="attackerId">Attacker network id.</param>
    /// <param name="nonce">Attacker's monotonic roll counter.</param>
    /// <returns>Whether the hit crits.</returns>
    public static bool RollCriticalHit(float critChance, in GameplayKey key, ulong tick, ulong attackerId, uint nonce) =>
        CombatRoll.Roll(critChance, key, CombatRoll.CriticalDomain, tick, attackerId, nonce);

    /// <summary>
    /// Applies a player's hit of <paramref name="damage"/> to each of <paramref name="targets"/> it can see. Survivors aggro
    /// on the attacker (and alert their pack); killed monsters go through the kill handler and are despawned. Returns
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
        EntityAttachmentStore<ThreatTable> threatStore = _simulation.Entities.GetAttachmentStore<ThreatTable>();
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
            if (!this.HasLineOfSight(attackerPos, targetPos))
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

                threatStore.GetOrAdd(target, static () => new ThreatTable()).AddThreat(attacker.Entity, dealt * 2f);
                if (_simulation.Entities.HasComponent<AiBrainComponent>(target))
                {
                    ref AiBrainComponent brain = ref _simulation.Entities.GetComponent<AiBrainComponent>(target);
                    if (brain.State is AiState.Idle or AiState.Patrol)
                    {
                        brain = brain with { State = AiState.Chase, TargetEntity = attacker.Entity, RepathCooldownTicks = 0 };
                    }
                    else if (brain.State == AiState.ReturnHome)
                    {
                        float reengageRadius = brain.LeashRadius * 0.85f;
                        if (Vector2.DistanceSquared(targetPos, brain.HomePosition) <= reengageRadius * reengageRadius)
                        {
                            brain = brain with { State = AiState.Chase, TargetEntity = attacker.Entity, RepathCooldownTicks = 0 };
                        }
                    }
                    else if (brain.State != AiState.Flee && !brain.TargetEntity.IsValid)
                    {
                        brain = brain with { TargetEntity = attacker.Entity, RepathCooldownTicks = 0 };
                    }
                }

                if (_simulation.Entities.HasVelocity(target) && knockbackSpeed > 0f)
                {
                    // The AI sets velocity every tick, so the push is held by KnockbackSystem, not written here.
                    _simulation.Entities.SetComponent(target, new KnockbackComponent(aimDir * knockbackSpeed, KnockbackComponent.DurationTicks));
                }

                // Pack social aggro: data-driven packs (monsters.json behavior.pack) alert same-pack allies in their
                // assist radius; monsters without a pack alert any monster within 160px.
                if (AiPack.HasPack(_simulation.Entities, target))
                {
                    _ = AiPack.CallForHelp(_simulation, target, targetPos, attacker.Entity, dealt * 0.8f, 1f, _packAggroScratch);
                }
                else
                {
                    this.AlertNearbyMonsters(target, targetPos, attacker.Entity, dealt * 0.8f, threatStore);
                }
            }
            else
            {
                _onMonsterKilled(attacker, targetIdentity.NetworkId, targetPos);
                _simulation.DespawnEntity(target);
            }

            this.QueueCombatHit(targetPos, strikerNetworkId != 0UL ? strikerNetworkId : attacker.Session.PlayerNetworkId, targetIdentity.NetworkId, dealt, remaining, isCritical, killed);
        }

        return anyDamaged;
    }

    private void AlertNearbyMonsters(Entity target, Vector2 targetPos, Entity attacker, float threat, EntityAttachmentStore<ThreatTable> threatStore)
    {
        _simulation.OverlapCircle(targetPos, 160f, _packAggroScratch, out int allyCount, _monsterLayer);
        for (int a = 0; a < allyCount; a++)
        {
            Entity ally = _packAggroScratch[a];
            if (ally == target || !_simulation.Entities.IsAlive(ally) || !_simulation.Entities.HasComponent<AiBrainComponent>(ally))
            {
                continue;
            }

            threatStore.GetOrAdd(ally, static () => new ThreatTable()).AddThreat(attacker, threat);
            ref AiBrainComponent allyBrain = ref _simulation.Entities.GetComponent<AiBrainComponent>(ally);
            if (allyBrain.State is AiState.Idle or AiState.Patrol)
            {
                allyBrain = allyBrain with { State = AiState.Chase, TargetEntity = attacker, RepathCooldownTicks = 0 };
            }
        }
    }

    /// <summary>Gets whether no wall stands between <paramref name="from"/> and <paramref name="to"/> (always true within 6px).</summary>
    public bool HasLineOfSight(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float dist = delta.Length();
        if (dist <= 6f)
        {
            return true;
        }

        Ray2D ray = new(from, delta / dist, dist - 4f);
        return !_worldPhysics.Raycast(in ray, out _);
    }

    /// <summary>Computes a wall-safe dash landing point along <paramref name="aimDir"/> up to <paramref name="distance"/>.</summary>
    public Vector2 ComputeDashLanding(Vector2 from, Vector2 aimDir, float distance)
    {
        if (distance <= 1f || aimDir.LengthSquared() <= 1e-4f)
        {
            return from;
        }

        Vector2 dir = Vector2.Normalize(aimDir);
        Ray2D ray = new(from, dir, distance + 10f);
        if (_worldPhysics.Raycast(in ray, out RaycastHit2D hit))
        {
            float safeDist = MathF.Max(0f, hit.Distance - 12f);
            return from + (dir * MathF.Min(distance, safeDist));
        }

        return from + (dir * distance);
    }

    /// <summary>Clamps a targeted ground-cast center along <paramref name="aimDir"/> so it cannot jump past solid walls.</summary>
    public Vector2 ComputeGroundCastPoint(Vector2 from, Vector2 aimDir, float distance)
    {
        if (distance <= 1f || aimDir.LengthSquared() <= 1e-4f)
        {
            return from;
        }

        Vector2 dir = Vector2.Normalize(aimDir);
        Ray2D ray = new(from, dir, distance);
        if (_worldPhysics.Raycast(in ray, out RaycastHit2D hit))
        {
            float safeDist = MathF.Max(0f, hit.Distance - 6f);
            return from + (dir * MathF.Min(distance, safeDist));
        }

        return from + (dir * distance);
    }

    /// <summary>Broadcasts a combat hit (or a heal, as negative damage) to the players near <paramref name="worldPos"/>.</summary>
    public void QueueCombatHit(
        Vector2 worldPos,
        ulong attackerNetId,
        ulong defenderNetId,
        float damage,
        float remainingHealth,
        bool isCritical,
        bool isKilled,
        ushort statusEffectId = 0,
        byte statusEffectLevel = 0)
    {
        _collectNearbyConnections(worldPos, _recipients);
        if (_recipients.Count == 0)
        {
            return;
        }

        OutboundBatch pending = _outbound.Pending;
        int offset = pending.Recipients.Count;
        pending.Recipients.AddRange(_recipients);
        pending.CombatHits.Add(new OutboundCombatHit(
            offset,
            _recipients.Count,
            attackerNetId,
            defenderNetId,
            damage,
            remainingHealth,
            isCritical,
            isKilled,
            statusEffectId,
            statusEffectLevel));
    }

    /// <summary>Broadcasts a skill or projectile cast from <paramref name="origin"/> aimed along <paramref name="aimDir"/>.</summary>
    public void QueueSkillCast(Vector2 origin, Vector2 aimDir, ulong casterNetId, byte abilitySlot, byte skillRank = 1)
    {
        _collectNearbyConnections(origin, _recipients);
        if (_recipients.Count == 0)
        {
            return;
        }

        OutboundBatch pending = _outbound.Pending;
        int offset = pending.Recipients.Count;
        pending.Recipients.AddRange(_recipients);
        pending.SkillCasts.Add(new OutboundSkillCast(
            offset,
            _recipients.Count,
            casterNetId,
            abilitySlot,
            origin.X + (aimDir.X * 64f),
            origin.Y + (aimDir.Y * 64f),
            skillRank));
    }
}
