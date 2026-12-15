// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Progression.Characters;
using Carbon.Items.Enhancement;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.BalanceSim;

/// <summary>
/// Every legal build of a tier's kit — forge +0 or +10, no enchant or the strongest budget-legal line set (each line at
/// the highest rank that fits, within the line cap, category budgets and incompatibilities) — at the first
/// and last level of the tier's band, measured against same-level content with <see cref="CombatModel"/>.
/// </summary>
internal sealed class BuildSearch(BalanceContent content, BalanceProfile profile, CombatModel combat, GearLadder ladder)
{
    private readonly ItemRules _rules = content.Economy.ItemRules;

    /// <summary>Measures every build.</summary>
    /// <returns>Builds, strongest first.</returns>
    public IReadOnlyList<BuildRow> Measure()
    {
        List<BuildRow> rows = [];
        for (int tier = 1; tier <= ladder.TierCount; tier++)
        {
            int bandEnd = Math.Min(99, Math.Min(profile.TargetLevel, ladder.BandEnd(tier)));
            foreach (int level in new[] { ladder.RequiredLevel[tier], bandEnd }.Distinct())
            {
                foreach (byte forge in new byte[] { 0, ItemEnhancementPolicy.MaxUpgradeLevel })
                {
                    foreach (bool enchant in new[] { false, true })
                    {
                        rows.Add(this.Evaluate(tier, level, forge, enchant));
                    }
                }
            }
        }

        rows.Sort(static (a, b) => b.PowerIndex.CompareTo(a.PowerIndex));
        return rows;
    }

    /// <summary>Builds a character wearing tier <paramref name="tier"/>'s kit at stage <paramref name="level"/>.</summary>
    /// <param name="tier">Gear tier.</param>
    /// <param name="level">Equivalent monster stage.</param>
    /// <param name="forge">Forge level of every piece.</param>
    /// <param name="enchant">Whether every piece carries its strongest legal enchant set.</param>
    /// <param name="explicitPower">Optional explicit combat Power (SM); defaults to the stage's threshold.</param>
    /// <returns>The character.</returns>
    public CharacterLoadout Dress(int tier, int level, byte forge, bool enchant, ulong? explicitPower = null)
    {
        CharacterLoadout hero = new(level);
        bool magicWeapon = false;
        for (int s = 0; s < GearLadder.Slots.Length; s++)
        {
            if (ladder.Kit(tier, s) is not { } item || !_rules.Items.TryGet(item.Id, out ItemArchetype? archetype))
            {
                continue;
            }

            if (GearLadder.Slots[s] == EquipmentSlotKind.MainHand && (archetype.Capabilities & ToolCapabilities.MagicFocus) != 0)
            {
                magicWeapon = true;
            }

            ItemEnchantments lines = enchant ? this.BestLines(archetype, tier) : default;
            hero.Equipment.SetSlot(CharacterLoadout.SlotOf(GearLadder.Slots[s]), new ItemSlot(item.Id, 1, (ulong)(s + 1), item.MaxDurability, forge, 0f, lines));
        }

        hero.AllocateAttributes(content.Progression, MatchWeaponAttributeSplit(profile.AttributeSplit, magicWeapon), explicitPower);
        return hero;
    }

    private static IReadOnlyList<double> MatchWeaponAttributeSplit(IReadOnlyList<double> split, bool isMagicWeapon)
    {
        if (!isMagicWeapon || split.Count < 4 || split[3] >= split[2])
        {
            return split;
        }

        double[] tuned = [.. split];
        (tuned[2], tuned[3]) = (tuned[3], tuned[2]);
        return tuned;
    }

    /// <summary>Measures one character against same-level content.</summary>
    /// <param name="hero">Character.</param>
    /// <returns>Power figures.</returns>
    public Power Assess(CharacterLoadout hero)
    {
        ArgumentNullException.ThrowIfNull(hero);
        DerivedCharacterStats stats = combat.Stats(hero);
        int level = hero.Level;
        MonsterCatalog catalog = content.Creatures.Catalog;

        // Same-level normal monsters of every land table, day spawns.
        List<double> ttk = [];
        List<double> ttd = [];
        foreach (SpawnTable table in content.Creatures.Spawning.SpawnTables)
        {
            foreach (SpawnTableEntry entry in table.Entries)
            {
                MonsterDefinition def = catalog.GetDefinition(catalog.GetIndex(entry.Monster));
                if (!def.IsSpawnableAt(level))
                {
                    continue;
                }

                ScaledMonsterStats monster = combat.Monster(def, level, isNight: false, MonsterRank.Normal);
                ttk.Add(combat.TimeToKill(hero, in stats, def, in monster));
                ttd.Add(Math.Min(3600d, combat.TimeToDie(def, in monster, MonsterRank.Normal, in stats)));
            }
        }

        double bossTtk = double.PositiveInfinity;
        double bossTtd = double.PositiveInfinity;
        string boss = string.Empty;
        foreach (BossLairConfig lair in content.Creatures.Spawning.LandBossLairs)
        {
            MonsterDefinition def = catalog.GetDefinition(catalog.GetIndex(lair.Monster));
            ScaledMonsterStats monster = combat.Monster(def, level, isNight: false, MonsterRank.Boss);
            double kill = combat.TimeToKill(hero, in stats, def, in monster);
            if (kill < bossTtk)
            {
                bossTtk = kill;
                bossTtd = combat.TimeToDie(def, in monster, MonsterRank.Boss, in stats);
                boss = def.Id;
            }
        }

        double dps = ttk.Count == 0 ? 0d : 1d / ttk.Average();
        double survive = ttd.Count == 0 ? 0d : ttd.Average();
        return new Power(stats.MaxHealth, ttk.Count == 0 ? 0d : ttk.Average(), survive, boss, bossTtk, bossTtd, Math.Sqrt(dps * survive));
    }

    private BuildRow Evaluate(int tier, int level, byte forge, bool enchant)
    {
        CharacterLoadout hero = this.Dress(tier, level, forge, enchant);
        Power power = this.Assess(hero);
        return new BuildRow(tier, level, forge, enchant, power);
    }

    // The strongest legal line set: weapons by damage (flat, then conditional counted active), armour by DEF percent.
    private ItemEnchantments BestLines(ItemArchetype item, int tier)
    {
        EnchantmentCatalog enchants = _rules.Enchantments;
        EnchantDefinition[] fits = [.. enchants.All.ToArray().Where(d => EnchantmentCatalog.FitsItem(d, item, tier))];
        bool weapon = item.Category == ItemCategory.Weapon;
        double Score(ItemEnchantments lines)
        {
            double Pct(EnchantEffect e) => enchants.SumEffect(in lines, e) * 0.01d;
            if (!weapon)
            {
                return Pct(EnchantEffect.ArmorPercent) + (Pct(EnchantEffect.HealthPerItemLevel) * 0.01d);
            }

            double bane = Math.Max(Pct(EnchantEffect.BeastBanePercent), Math.Max(Pct(EnchantEffect.UndeadBanePercent), Pct(EnchantEffect.ElementalBanePercent)));
            return ((1d + Pct(EnchantEffect.WeaponDamagePercent)) * (1d + bane + Pct(EnchantEffect.ExecuteDamagePercent))) - 1d;
        }

        ItemEnchantments best = default;
        double bestScore = 0d;
        void Walk(int start, ItemEnchantments lines)
        {
            double score = Score(lines);
            if (score > bestScore)
            {
                bestScore = score;
                best = lines;
            }

            if (lines.Count >= enchants.GetMaxLines(tier))
            {
                return;
            }

            for (int i = start; i < fits.Length; i++)
            {
                EnchantDefinition def = fits[i];
                if (!enchants.CanAdd(def, in lines))
                {
                    continue;
                }

                float room = enchants.GetBudget(def.Category) - enchants.GetUsedBudget(in lines, def.Category);
                for (byte rank = def.MaxRank; rank >= 1; rank--)
                {
                    if (def.BudgetAt(rank) <= room + 1e-4f && lines.TryAppend(new EnchantLine(def.Id, rank), out ItemEnchantments next))
                    {
                        Walk(i + 1, next);
                        break;
                    }
                }
            }
        }

        Walk(0, default);
        return best;
    }
}

/// <summary>A character's strength against same-level content.</summary>
/// <param name="MaxHealth">Max health.</param>
/// <param name="NormalTimeToKill">Mean seconds to kill a same-level normal monster.</param>
/// <param name="NormalTimeToDie">Mean seconds a same-level normal monster needs to kill the character.</param>
/// <param name="Boss">Fastest-killed land boss.</param>
/// <param name="BossTimeToKill">Seconds to kill it.</param>
/// <param name="BossTimeToDie">Seconds it needs to kill the character.</param>
/// <param name="Index">√(kills per second × seconds survived): offense and defense in one number.</param>
internal sealed record Power(double MaxHealth, double NormalTimeToKill, double NormalTimeToDie, string Boss, double BossTimeToKill, double BossTimeToDie, double Index);

/// <summary>One legal build.</summary>
/// <param name="Tier">Gear tier.</param>
/// <param name="Level">Character level.</param>
/// <param name="Forge">Forge level of every piece.</param>
/// <param name="Enchanted">Whether every piece carries its best legal enchant set.</param>
/// <param name="Power">Strength.</param>
internal sealed record BuildRow(int Tier, int Level, byte Forge, bool Enchanted, Power Power)
{
    /// <summary>Gets the power index.</summary>
    public double PowerIndex => this.Power.Index;

    /// <summary>Gets a short label.</summary>
    public string Name => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"tier {this.Tier} +{this.Forge}{(this.Enchanted ? " enchanted" : string.Empty)} @ L{this.Level}");
}
