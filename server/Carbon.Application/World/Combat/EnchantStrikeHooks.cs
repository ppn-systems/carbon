// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Items.Catalog;
using Carbon.Items.Enchanting;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat;

/// <summary>
/// The weapon enchant effects of a player's basic hit (melee swing or weapon shot, not skills; ADR-052), read from the
/// player's <see cref="EnchantProfile"/>: bane and executioner scale the damage before armor, and after the hit landed
/// life thirst heals, mana siphon restores mana and a bleed rune may apply the existing <c>bleeding</c> status. Every
/// effect runs through an existing system; nothing here allocates. Called only under the world lock.
/// </summary>
internal sealed class EnchantStrikeHooks
{
    /// <summary>Health fraction below which the executioner line applies.</summary>
    public const float ExecuteHealthFraction = 0.25f;

    /// <summary>Status effect a bleed rune applies.</summary>
    public const string BleedEffectKey = "bleeding";

    private readonly WorldSimulation _simulation;
    private readonly Func<StatusEffectService> _statusEffects;
    private readonly IGameplayEntropy _entropy;
    private readonly IWorldClock _clock;
    private readonly Func<ulong, ushort> _resolveArchetype;
    private Dictionary<ushort, EnchantEffect> _baneByArchetype = [];

    /// <summary>Initializes a new instance of the <see cref="EnchantStrikeHooks"/> class.</summary>
    /// <param name="simulation">World simulation.</param>
    /// <param name="statusEffects">Status effect service (resolved lazily; it is built after combat).</param>
    /// <param name="entropy">Secret roll keys (ADR-026).</param>
    /// <param name="clock">The world clock.</param>
    /// <param name="resolveArchetype">Monster archetype of a network id (0 when not a monster).</param>
    public EnchantStrikeHooks(
        WorldSimulation simulation,
        Func<StatusEffectService> statusEffects,
        IGameplayEntropy entropy,
        IWorldClock clock,
        Func<ulong, ushort> resolveArchetype)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _resolveArchetype = resolveArchetype ?? throw new ArgumentNullException(nameof(resolveArchetype));
    }

    /// <summary>
    /// Rebuilds the monster archetype → bane family map from <c>enchantments.json</c> families and the monster catalog
    /// ids (<paramref name="archetypeByMonsterId"/>). Unknown monster ids are refused by the server config load.
    /// </summary>
    /// <param name="rules">Item rules holding the enchant families.</param>
    /// <param name="archetypeByMonsterId">Monster catalog id → archetype id.</param>
    public void Configure(ItemRules rules, IReadOnlyDictionary<string, ushort> archetypeByMonsterId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(archetypeByMonsterId);
        Dictionary<ushort, EnchantEffect> map = [];
        AddFamily(map, rules.Enchantments, "beast", EnchantEffect.BeastBanePercent, archetypeByMonsterId);
        AddFamily(map, rules.Enchantments, "undead", EnchantEffect.UndeadBanePercent, archetypeByMonsterId);
        AddFamily(map, rules.Enchantments, "elemental", EnchantEffect.ElementalBanePercent, archetypeByMonsterId);
        _baneByArchetype = map;
    }

    /// <summary>Gets the bane effect that applies against monsters of <paramref name="archetypeId"/>.</summary>
    /// <param name="archetypeId">Monster archetype.</param>
    /// <returns>The bane effect, or <see cref="EnchantEffect.None"/>.</returns>
    public EnchantEffect GetBaneEffect(ushort archetypeId) =>
        _baneByArchetype.TryGetValue(archetypeId, out EnchantEffect effect) ? effect : EnchantEffect.None;

    /// <summary>Scales a weapon hit on <paramref name="target"/> by the attacker's bane and executioner lines.</summary>
    /// <param name="attacker">Attacking player.</param>
    /// <param name="target">Target entity.</param>
    /// <param name="targetNetworkId">Target network id.</param>
    /// <param name="damage">Damage before armor.</param>
    /// <returns>The scaled damage.</returns>
    public float ScaleDamage(PlayerState attacker, Entity target, ulong targetNetworkId, float damage)
    {
        ref readonly EnchantProfile profile = ref attacker.Enchants;
        float percent = 0f;
        EnchantEffect bane = this.GetBaneEffect(_resolveArchetype(targetNetworkId));
        if (bane != EnchantEffect.None)
        {
            percent += profile[bane];
        }

        float execute = profile[EnchantEffect.ExecuteDamagePercent];
        if (execute > 0f && _simulation.Entities.HasHealth(target))
        {
            HealthComponent hp = _simulation.Entities.GetHealth(target);
            if (hp.Max > 0f && hp.Current < hp.Max * ExecuteHealthFraction)
            {
                percent += execute;
            }
        }

        return percent > 0f ? damage * (1f + (percent * 0.01f)) : damage;
    }

    /// <summary>Applies life thirst, mana siphon and bleed rune after a weapon hit took <paramref name="dealt"/> health.</summary>
    /// <param name="attacker">Attacking player.</param>
    /// <param name="target">Target entity (may have died).</param>
    /// <param name="targetNetworkId">Target network id.</param>
    /// <param name="dealt">Health the hit took, never more than the target had left.</param>
    /// <param name="killed">Whether the hit killed the target.</param>
    public void OnHit(PlayerState attacker, Entity target, ulong targetNetworkId, float dealt, bool killed)
    {
        if (dealt <= 0f)
        {
            return;
        }

        ref readonly EnchantProfile profile = ref attacker.Enchants;
        float lifesteal = profile[EnchantEffect.LifestealPercent];
        if (lifesteal > 0f && !attacker.IsDead && _simulation.Entities.HasHealth(attacker.Entity))
        {
            HealthComponent hp = _simulation.Entities.GetHealth(attacker.Entity);
            if (hp.Current < hp.Max)
            {
                _simulation.Entities.SetHealth(attacker.Entity, HealthMath.Heal(in hp, dealt * lifesteal * 0.01f));
                _simulation.MarkDirty(attacker.Entity, EntityDirtyMask.Health);
            }
        }

        float mana = profile[EnchantEffect.ManaOnHit];
        if (mana > 0f && attacker.RestoreMana(mana))
        {
            attacker.IsStatsDirty = true;
        }

        float bleed = profile[EnchantEffect.BleedChancePercent];
        if (bleed <= 0f || killed || !_simulation.Entities.IsAlive(target))
        {
            return;
        }

        StatusEffectService statuses = _statusEffects();
        if (!statuses.Catalog.TryGetByKey(BleedEffectKey, out StatusEffectDefinition definition))
        {
            return;
        }

        ulong tick = _clock.CurrentTick;
        DeterministicRandom rng = _entropy.KeyAt(tick).CreateRandom(GameplayDomain.EnchantHit, tick, attacker.Session.PlayerNetworkId, targetNetworkId);
        if (rng.NextFloat() < bleed * 0.01f)
        {
            _ = statuses.Attach(target);
            _ = statuses.Apply(target, definition, attacker.Entity, StatusSource.Skill, 0);
        }
    }

    private static void AddFamily(
        Dictionary<ushort, EnchantEffect> map,
        EnchantmentCatalog catalog,
        string family,
        EnchantEffect effect,
        IReadOnlyDictionary<string, ushort> archetypeByMonsterId)
    {
        IReadOnlyList<string> monsters = catalog.GetFamilyMonsters(family);
        for (int i = 0; i < monsters.Count; i++)
        {
            if (archetypeByMonsterId.TryGetValue(monsters[i], out ushort archetype))
            {
                map[archetype] = effect;
            }
        }
    }
}
