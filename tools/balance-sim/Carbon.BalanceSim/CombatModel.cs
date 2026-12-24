// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Combat.Damage;
using Carbon.Combat.Stats;
using Carbon.Contracts.Entities;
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
/// <see cref="ProgressionConfig.Mitigate"/>.
/// </summary>
internal sealed class CombatModel
{
    private const float TicksPerSecond = 30f;
    // Mirrors EnchantStrikeHooks.ExecuteHealthFraction; pinned by tests/server/Carbon.Host.Tests/BalanceSimMirrorTests.cs.
    private const double ExecuteHealthFraction = 0.25d;
    private static readonly (string Family, EnchantEffect Effect)[] s_banes =
    [
        ("beast", EnchantEffect.BeastBanePercent), ("undead", EnchantEffect.UndeadBanePercent), ("elemental", EnchantEffect.ElementalBanePercent),
    ];
    private readonly BalanceContent _content;
    private readonly BalanceProfile _profile;
    private readonly System.Collections.Generic.Dictionary<int, float> _distanceByLevel = [];
    private readonly WorldSimulation _probeWorld = new();
    private readonly Entity _probe;
    private readonly StatSheet _probeSheet;

    public CombatModel(BalanceContent content, BalanceProfile profile)
    {
        _content = content;
        _profile = profile;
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
        CharacterStatCalculator.Compute(_content.Economy.ItemRules, _content.Progression, ushort.MaxValue, loadout.Equipment, 0, loadout.Progression);

    /// <summary>Gets the expected damage per second against a target of <paramref name="armor"/>.</summary>
    /// <param name="loadout">Character.</param>
    /// <param name="stats">Its stats.</param>
    /// <param name="armor">Target armor (scaled monster armor).</param>
    /// <returns>Damage per second.</returns>
    public double DamagePerSecond(CharacterLoadout loadout, in DerivedCharacterStats stats, float armor)
    {
        ItemRules rules = _content.Economy.ItemRules;
        ItemSlot weapon = ToolUsagePolicy.GetWieldable(rules, loadout.Weapon, ushort.MaxValue);
        float strike = ToolUsagePolicy.EvaluateCombatStrike(rules, in weapon, stats.DamageBonus).Damage;
        bool hasDef = !weapon.IsEmpty && rules.Items.TryGet(weapon.ItemId, out ItemArchetype? foundDef) && foundDef is not null;
        ItemArchetype? def = hasDef ? rules.Items.TryGet(weapon.ItemId, out ItemArchetype? resolved) ? resolved : null : null;
        bool magic = def is not null && (def.Capabilities & ToolCapabilities.MagicFocus) != 0;
        bool ranged = def is not null && (def.Capabilities & (ToolCapabilities.RangedBow | ToolCapabilities.MagicFocus)) != 0;
        float masteryDamage;
        float masteryCrit = 0f;
        if (ranged && def is not null)
        {
            masteryDamage = SkillMasteryPolicy.EvaluateRanged(def, _content.Skills, loadout.Progression).DamageMultiplier;
        }
        else
        {
            MeleeMasteryBonus melee = SkillMasteryPolicy.EvaluateMelee(rules, _content.Skills, in weapon, loadout.Progression);
            masteryDamage = melee.DamageMultiplier;
            masteryCrit = melee.BonusCritChance;
        }

        float multiplier = magic ? stats.SpellPowerMultiplier : stats.AttackMultiplier;
        double critChance = Math.Min(stats.CritChance + masteryCrit, (double)_content.Progression.Caps.CritChance);
        double crit = 1d + (critChance * (stats.CritDamage - 1d));
        _probeSheet.SetBase(StatKind.Defense, armor);
        float landed = new ArmorDamageMitigation().Mitigate(_probeWorld, _probe, strike * masteryDamage * multiplier);
        double swing = _profile.BaseSwingSeconds / Math.Max(1d, stats.AttackSpeedMultiplier);
        return landed * crit / swing;
    }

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
        double plain = monster.MaxHealth / Math.Max(1e-3, this.DamagePerSecond(loadout, in stats, monster.Armor) + reflected);

        // Bane and executioner lines as the server's EnchantStrikeHooks.ScaleDamage applies them (server code the tool
        // may not reference): the weapon's bane percent against monsters of that enchantments.json family, plus the
        // executioner percent on hits while the target is under a quarter of its health.
        EnchantmentCatalog enchants = _content.Economy.ItemRules.Enchantments;
        ItemSlot weapon = loadout.Weapon;
        double bane = 0d;
        foreach ((string family, EnchantEffect effect) in s_banes)
        {
            if (enchants.GetFamilyMonsters(family).Contains(def.Id))
            {
                bane += enchants.SumEffect(weapon.Enchantments, effect);
            }
        }

        double execute = enchants.SumEffect(weapon.Enchantments, EnchantEffect.ExecuteDamagePercent) +
            rules.Gems.Sum(rules, loadout.Equipment, 0)[GemStat.ExecuteDamagePercent];
        double head = (1d - ExecuteHealthFraction) / (1d + (bane * 0.01d));
        double tail = ExecuteHealthFraction / (1d + ((bane + execute) * 0.01d));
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
            DamageKind kind = attack.Kind == AttackKind.Spell ? DamageKind.Magical : DamageKind.Physical;
            float hit = _content.Progression.Mitigate(monster.Damage * attack.DamageMultiplier, kind, in stats, monster.Level);
            sum += hit / Math.Max(0.1d, cycle);
            count++;
        }

        double dodge = _content.Progression.GetEvasionChance(in stats, monster.Level);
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
