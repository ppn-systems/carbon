// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.Clock;
using System;
using System.Linq;
using System.Numerics;
using Carbon.Combat.Attacks;
using Carbon.Combat.Damage;
using Carbon.Combat.Stats;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Items.Catalog.Tools;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;

namespace Carbon.BalanceSim;

/// <summary>
/// Fight arithmetic between the simulated character and a monster, built only from engine calls: weapon damage from
/// <see cref="ToolUsagePolicy.EvaluateCombatStrike"/>, character stats from <see cref="CharacterStatCalculator"/>,
/// monster stats from <see cref="MonsterScaling"/> and <see cref="MonsterRankPolicy"/>, monster armor through the real
/// <see cref="ArmorDamageMitigation"/> on a probe entity, and the character's defense through
/// <see cref="MitigationConfig.Mitigate"/>.
/// </summary>
internal sealed class CombatModel
{
    private const float TicksPerSecond = FixedTickClock.WorldTickRate;
    private static readonly EnchantEffect[] s_effects = Enum.GetValues<EnchantEffect>();
    private readonly BalanceContent _content;
    private readonly System.Collections.Generic.Dictionary<int, float> _distanceByLevel = [];
    private readonly WorldSimulation _probeWorld = new();
    private readonly Entity _probe;
    private readonly StatSheet _probeSheet;
    private readonly StatusEffectDefinition _bleeding;

    public CombatModel(BalanceContent content)
    {
        _content = content;
        if (!StatusEffectLoader.FromJson(content.Text("status_effects")).TryGetByKey("bleeding", out _bleeding))
        {
            throw new InvalidOperationException("status_effects.json has no bleeding effect.");
        }
        _probe = _probeWorld.SpawnEntity(Vector2.Zero, 8f);
        _probeSheet = _probeWorld.Entities.GetAttachmentStore<StatSheet>().GetOrAdd(_probe, static () => new StatSheet());
    }

    /// <summary>Gets the distance from the origin where monsters are <paramref name="level"/> (the player's farming ring).</summary>
    /// <param name="level">Monster level.</param>
    /// <returns>World distance.</returns>
    public float DistanceFor(int level)
    {
        int clamped = Math.Clamp(level, 1, _content.Creatures.Spawning.Level.MaxLevel);
        if (!_distanceByLevel.TryGetValue(clamped, out float distance))
        {
            distance = this.SolveDistance(clamped);
            _distanceByLevel[clamped] = distance;
        }

        return distance;
    }

    /// <summary>Scales <paramref name="def"/> at <paramref name="level"/> exactly as the spawner does.</summary>
    /// <param name="def">Monster.</param>
    /// <param name="level">Level.</param>
    /// <param name="isNight">Night spawn.</param>
    /// <param name="rank">Rolled rank.</param>
    /// <returns>Scaled, ranked stats.</returns>
    public ScaledMonsterStats Monster(MonsterDefinition def, int level, bool isNight, MonsterRank rank)
    {
        ScaledMonsterStats scaled = _content.Scaling.Compute(this.DistanceFor(level), isNight, def);
        return MonsterRankPolicy.ApplyRank(_content.Creatures.Spawning.Ranks, in scaled, rank);
    }

    /// <summary>Gets the character's derived stats (ADR-080: no player equip level locks).</summary>
    /// <param name="loadout">Character.</param>
    /// <returns>Stats.</returns>
    public DerivedCharacterStats Stats(CharacterLoadout loadout) =>
        CharacterStatCalculator.Compute(_content.Economy.ItemRules, _content.Progression, loadout.Equipment, 0, loadout.Progression);

    /// <summary>Gets the expected damage per second against a target of <paramref name="armor"/>.</summary>
    /// <param name="loadout">Character.</param>
    /// <param name="stats">Its stats.</param>
    /// <param name="armor">Target armor (scaled monster armor).</param>
    /// <returns>Damage per second.</returns>
    public double DamagePerSecond(CharacterLoadout loadout, in DerivedCharacterStats stats, float armor)
    {
        ItemRules rules = _content.Economy.ItemRules;
        ItemSlot weapon = loadout.Weapon;
        float strike = ToolUsagePolicy.EvaluateCombatStrike(rules, in weapon, stats.DamageBonus).Damage;
        bool hasDef = !weapon.IsEmpty && rules.Items.TryGet(weapon.ItemId, out ItemArchetype? foundDef) && foundDef is not null;
        ItemArchetype? def = hasDef ? rules.Items.TryGet(weapon.ItemId, out ItemArchetype? resolved) ? resolved : null : null;
        bool magic = def is not null && (def.Capabilities & ToolCapabilities.MagicFocus) != 0;
        bool ranged = def is not null && (def.Capabilities & (ToolCapabilities.RangedBow | ToolCapabilities.MagicFocus)) != 0;
        float masteryDamage;
        MeleeMasteryBonus melee = new(1f, 0f);
        if (ranged && def is not null)
        {
            masteryDamage = SkillMasteryPolicy.EvaluateRanged(def, _content.Skills, loadout.Progression).DamageMultiplier;
        }
        else
        {
            melee = SkillMasteryPolicy.EvaluateMelee(rules, _content.Skills, in weapon, loadout.Progression);
            masteryDamage = melee.DamageMultiplier;
        }

        float multiplier = magic ? stats.SpellPowerMultiplier : stats.AttackMultiplier;
        double critChance = melee.TotalCritChance(stats.CritChance, _content.Progression.Caps.CritChance);
        double crit = 1d + (critChance * (stats.CritDamage - 1d));
        _probeSheet.SetBase(StatKind.Defense, armor);
        float landed = new ArmorDamageMitigation().Mitigate(_probeWorld, _probe, strike * masteryDamage * multiplier);
        return landed * crit / SwingSeconds(in stats);
    }

    /// <summary>Gets the seconds between two swings of a character, at the world's tick rate.</summary>
    /// <param name="stats">Its stats.</param>
    /// <returns>Seconds.</returns>
    public static double SwingSeconds(in DerivedCharacterStats stats) =>
        SwingInterval.Ticks(FixedTickClock.WorldTickRate, stats.AttackSpeedMultiplier) / (double)TicksPerSecond;

    /// <summary>Gets the seconds to kill a monster.</summary>
    /// <param name="loadout">Character.</param>
    /// <param name="stats">Its stats.</param>
    /// <param name="def">Monster definition (its bane family).</param>
    /// <param name="monster">Monster stats.</param>
    /// <returns>Seconds.</returns>
    public double TimeToKill(CharacterLoadout loadout, in DerivedCharacterStats stats, MonsterDefinition def, in ScaledMonsterStats monster)
    {
        ArgumentNullException.ThrowIfNull(def);
        // Set and gem thorns (ADR-087, ADR-093) reflect a share of the damage taken. Counted on every attack and before
        // the monster's armor, so it is an upper bound.
        ItemRules rules = _content.Economy.ItemRules;
        double thorns = (rules.ItemSets.Sum(loadout.Equipment).ThornsPercent +
            rules.Gems.Sum(rules, loadout.Equipment, 0)[GemStat.ThornsPercent]) * 0.01d;
        double reflected = thorns <= 0d ? 0d : thorns * this.IncomingDamagePerSecond(def, in monster, MonsterRank.Normal, in stats);
        double bleeding = this.BleedPerSecond(loadout, in stats, monster.MaxHealth);
        double plain = monster.MaxHealth / Math.Max(1e-3, this.DamagePerSecond(loadout, in stats, monster.Armor) + reflected + bleeding);

        // Bane and executioner lines as WeaponEnchantDamage adds them to a blow: the weapon's bane percent against
        // monsters of that enchantments.json family, plus the executioner percent on the hits of the health below its share.
        EnchantmentCatalog enchants = _content.Economy.ItemRules.Enchantments;
        ItemSlot weapon = loadout.Weapon;
        double bane = 0d;
        foreach (EnchantEffect effect in s_effects)
        {
            if (EnchantmentCatalog.GetBaneFamily(effect) is { } family && enchants.GetFamilyMonsters(family).Contains(def.Id))
            {
                bane += enchants.SumEffect(weapon.Enchantments, effect);
            }
        }

        double execute = enchants.SumEffect(weapon.Enchantments, EnchantEffect.ExecuteDamagePercent) +
            rules.Gems.Sum(rules, loadout.Equipment, 0)[GemStat.ExecuteDamagePercent];
        // What a blow of one damage becomes while the target is healthy, and once it is nearly dead.
        float healthy = WeaponEnchantDamage.Scale(1f, (float)bane, (float)execute, health: 1f, maxHealth: 1f);
        float nearlyDead = WeaponEnchantDamage.Scale(1f, (float)bane, (float)execute, health: 0f, maxHealth: 1f);
        double head = (1d - WeaponEnchantDamage.ExecuteHealthFraction) / healthy;
        double tail = WeaponEnchantDamage.ExecuteHealthFraction / nearlyDead;
        return plain * (head + tail);
    }

    /// <summary>Gets the damage per second a monster deals to the character after defense and dodge.</summary>
    /// <param name="def">Monster definition (its attacks).</param>
    /// <param name="monster">Monster stats.</param>
    /// <param name="rank">Monster rank (unlocks rank-gated attacks).</param>
    /// <param name="stats">Character stats.</param>
    /// <returns>Incoming damage per second.</returns>
    public double IncomingDamagePerSecond(MonsterDefinition def, in ScaledMonsterStats monster, MonsterRank rank, in DerivedCharacterStats stats)
    {
        // The brain cycles through the attacks its range and cooldowns allow: the average over the attacks the rank
        // unlocks. Each attack repeats at its cooldown or its full swing, whichever is longer.
        double sum = 0d;
        int count = 0;
        foreach (AttackProfileDefinition attack in def.Attacks)
        {
            if (attack.DamageMultiplier <= 0f || attack.RequiredRank > (byte)rank)
            {
                continue;
            }

            uint swingTicks = attack.WindupTicks + attack.TravelTicks + attack.ActiveTicks + attack.RecoveryTicks;
            double cycle = Math.Max(attack.CooldownTicks, swingTicks) / TicksPerSecond;
            DamageKind kind = MonsterDamageKind.Of(def.Casts, attack.Kind);
            float hit = _content.Progression.Mitigation.Mitigate(monster.Damage * attack.DamageMultiplier, kind, in stats, monster.Level);
            sum += hit / Math.Max(0.1d, cycle);
            count++;
        }

        double dodge = _content.Progression.Mitigation.GetEvasionChance(in stats, monster.Level);
        return count == 0 ? 0d : sum / count * (1d - dodge);
    }

    /// <summary>Gets the seconds the character survives a monster with no healing.</summary>
    /// <param name="def">Monster.</param>
    /// <param name="monster">Monster stats.</param>
    /// <param name="rank">Rank.</param>
    /// <param name="stats">Character stats.</param>
    /// <returns>Seconds (infinite when the monster cannot hurt).</returns>
    public double TimeToDie(MonsterDefinition def, in ScaledMonsterStats monster, MonsterRank rank, in DerivedCharacterStats stats)
    {
        double incoming = this.IncomingDamagePerSecond(def, in monster, rank, in stats);
        return incoming <= 0d ? double.PositiveInfinity : stats.MaxHealth / incoming;
    }

    // Gem bleeding (ADR-198): the stacks a fight keeps up on average, counted as if the fight were long enough to reach them,
    // so it is an upper bound.
    private double BleedPerSecond(CharacterLoadout loadout, in DerivedCharacterStats stats, float maxHealth)
    {
        double chance = _content.Economy.ItemRules.Gems.Sum(_content.Economy.ItemRules, loadout.Equipment, 0)[GemStat.BleedChancePercent] * 0.01d;
        double stacks = Math.Min(_bleeding.MaxStacks, chance * _bleeding.DurationSeconds / SwingSeconds(in stats));
        return stacks * _bleeding.Magnitude * maxHealth / _bleeding.TickIntervalSeconds;
    }

    private float SolveDistance(int level)
    {
        // The smallest distance whose floor level is `level` (level is non-decreasing in distance), nudged inside.
        float lo = 0f;
        float hi = 1_000_000f;
        for (int i = 0; i < 80; i++)
        {
            float mid = (lo + hi) / 2f;
            if (_content.Scaling.EvaluateLevel(mid, out _) >= level)
            {
                hi = mid;
            }
            else
            {
                lo = mid;
            }
        }

        return hi + 1f;
    }
}
