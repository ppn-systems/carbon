// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Items.Sets;
using Carbon.Items.Sockets;
using Carbon.Progression.Config;

namespace Carbon.Progression.Characters;

/// <summary>
/// Derived character stats from synced data only: <c>progression.json</c> (<see cref="ProgressionConfig"/>) and the
/// equipped items' stats from <c>items.json</c> (<see cref="ItemRules"/>). The server and the client's stat preview
/// call the same code, so the preview always matches what the server will compute.
/// </summary>
public static class CharacterStatCalculator
{
    /// <summary>
    /// Computes derived stats from <paramref name="config"/> (<c>progression.json</c>): base stats, attribute
    /// allocations, race modifiers, equipped armor and accessories (slots <c>36..41</c>), and the held weapon, with caps applied.
    /// </summary>
    /// <param name="rules">Item rules (armor and weapon stats).</param>
    /// <param name="config">Progression tuning.</param>
    /// <param name="inventory">Inventory with equipment slots.</param>
    /// <param name="selectedHotbarSlot">Held hotbar slot (<see cref="byte.MaxValue"/> = none).</param>
    /// <param name="progression">Attribute allocations.</param>
    /// <param name="raceModifiers">The character's race stat changes (ADR-042), or <see langword="null"/>.</param>
    /// <returns>The derived stats.</returns>
    public static DerivedCharacterStats Compute(
        ItemRules rules,
        ProgressionConfig config,
        InventoryContainer inventory,
        byte selectedHotbarSlot,
        CharacterProgressionState? progression,
        StatBlock? raceModifiers = null)
    {
        GearStatBonus gear = SumGear(rules, inventory, selectedHotbarSlot);
        return ComputeFromGear(config, progression, in gear, raceModifiers);
    }

    /// <summary>
    /// Computes derived stats from base stats, race modifiers, attribute allocations, and summed gear bonuses, then applies the caps.
    /// </summary>
    /// <param name="config">Progression tuning.</param>
    /// <param name="progression">Allocations (<see langword="null"/> = none).</param>
    /// <param name="gear">Summed equipment bonuses.</param>
    /// <param name="raceModifiers">The character's race stat changes from <c>races.json</c> (ADR-042), or <see langword="null"/>.</param>
    /// <returns>The derived stats.</returns>
    public static DerivedCharacterStats ComputeFromGear(
        ProgressionConfig config, CharacterProgressionState? progression, in GearStatBonus gear, StatBlock? raceModifiers = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        StatAccumulator acc = default;
        acc.Add(config.BaseStats, 1f);
        if (raceModifiers is not null)
        {
            acc.Add(raceModifiers, 1f);
        }

        if (progression is not null)
        {
            for (int i = 0; i < CharacterProgressionState.MaxAttributeSlots; i++)
            {
                PrimaryAttributeId id = (PrimaryAttributeId)i;
                uint points = progression.GetAttribute(id);
                StatBlock? block = points == 0U ? null : config.Attributes.Get(id);
                if (block is not null)
                {
                    acc.Add(block, points);
                }
            }
        }

        acc.MaxHealth += gear.MaxHealth;
        acc.MaxMana += gear.MaxMana;
        acc.Defense += gear.Defense;
        acc.MagicResist += gear.Defense * config.ArmorMagicResistFraction;
        acc.CritChance += gear.CritChance;
        acc.CritDamage += gear.CritDamage;
        acc.AttackSpeed += gear.AttackSpeed;
        acc.MoveSpeed += gear.MoveSpeed;
        acc.MaxHealth *= 1f + gear.MaxHealthBonus;
        acc.MaxMana *= 1f + gear.MaxManaBonus;

        return new DerivedCharacterStats(
            acc.MaxHealth,
            acc.MaxMana,
            acc.MaxStamina,
            acc.Defense,
            acc.Attack,
            MathF.Min(config.Caps.MoveSpeed, acc.MoveSpeed),
            acc.SpellPower,
            acc.MagicResist,
            MathF.Min(config.Caps.CritChance, acc.CritChance),
            MathF.Min(config.Caps.CritDamage, acc.CritDamage),
            MathF.Min(config.Caps.AttackSpeed, acc.AttackSpeed),
            acc.Evasion,
            (acc.HealthRegen + (acc.MaxHealth * config.HealthRegenMaxHealthFraction)) * (1f + gear.HealthRegenBonus),
            acc.ManaRegen + (acc.MaxMana * config.ManaRegenMaxManaFraction),
            gear.DamageBonus);
    }

    /// <summary>
    /// Sums the bonuses of equipped armor and accessories (slots <c>36..41</c>) and the held weapon, enhancement and
    /// enchant lines (ADR-052) and armor set bonuses (ADR-087) included. Gear has no level requirement (ADR-080): every equipped item counts.
    /// </summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="inventory">Inventory with equipment slots.</param>
    /// <param name="selectedHotbarSlot">Held hotbar slot (<see cref="byte.MaxValue"/> = none).</param>
    /// <returns>The summed gear bonuses.</returns>
    public static GearStatBonus SumGear(ItemRules rules, InventoryContainer inventory, byte selectedHotbarSlot)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(inventory);

        float hp = 0f;
        float mp = 0f;
        float def = 0f;
        float crit = 0f;
        float attackSpeed = 0f;
        float moveSpeed = 0f;
        EnchantmentCatalog enchants = rules.Enchantments;
        ItemSetBonus sets = rules.ItemSets.Sum(inventory);

        // ADR-093 D5: gem percentages add to the same totals as enchantments and set bonuses, never multiply them.
        GemBonus gems = rules.Gems.Sum(rules.Items, inventory, selectedHotbarSlot);
        for (int slotIdx = PlayerInventoryLayout.HeadSlot; slotIdx <= PlayerInventoryLayout.Accessory2Slot && slotIdx < inventory.Capacity; slotIdx++)
        {
            ItemSlot armor = inventory.GetSlot(slotIdx);
            if (armor.IsEmpty)
            {
                continue;
            }

            float upgMult = ItemEnhancementPolicy.GetStatMultiplier(rules, ItemEnhancementPolicy.GetUpgradeLevel(in armor));
            hp += rules.GetArmorBonusHealth(armor.ItemId) * upgMult;
            mp += rules.GetArmorBonusMana(armor.ItemId) * upgMult;
            def += rules.GetArmorDefense(armor.ItemId) * upgMult * (1f + (
                (enchants.SumEffect(in armor, EnchantEffect.ArmorPercent) + sets.ArmorPercent + rules.Gems.GetArmorPercent(in armor)) * 0.01f));
            AddEnchantStats(rules, in armor, ref hp, ref mp, ref crit, ref attackSpeed, ref moveSpeed);
        }

        if (selectedHotbarSlot < PlayerInventoryLayout.HotbarCount && selectedHotbarSlot < inventory.Capacity)
        {
            ItemSlot held = inventory.GetSlot(selectedHotbarSlot);
            if (!held.IsEmpty &&
                rules.Items.TryGet(held.ItemId, out ItemArchetype? heldDef) &&
                heldDef.Category == ItemCategory.Weapon)
            {
                float upgMult = ItemEnhancementPolicy.GetStatMultiplier(rules, ItemEnhancementPolicy.GetUpgradeLevel(in held));
                hp += MathF.Max(0f, heldDef.BonusHealth) * upgMult;
                mp += MathF.Max(0f, heldDef.BonusMana) * upgMult;
                def += MathF.Max(0f, heldDef.ArmorDefense) * upgMult;
                crit += MathF.Max(0f, heldDef.CritChance);
                attackSpeed += MathF.Max(0f, heldDef.AttackSpeedBonus);
                AddEnchantStats(rules, in held, ref hp, ref mp, ref crit, ref attackSpeed, ref moveSpeed);
            }
        }

        crit += (sets.CritChancePercent + gems[GemStat.CritChancePercent]) * 0.01f;
        attackSpeed += (sets.AttackSpeedPercent + gems[GemStat.AttackSpeedPercent]) * 0.01f;
        moveSpeed += (sets.MoveSpeedPercent + gems[GemStat.MoveSpeedPercent]) * 0.01f;
        return new GearStatBonus(hp, mp, def, crit, attackSpeed, moveSpeed)
        {
            MaxHealthBonus = (sets.MaxHealthPercent + gems[GemStat.MaxHealthPercent]) * 0.01f,
            MaxManaBonus = (sets.MaxManaPercent + gems[GemStat.MaxManaPercent]) * 0.01f,
            DamageBonus = (sets.DamagePercent + gems[GemStat.DamagePercent]) * 0.01f,
            CritDamage = gems[GemStat.CritDamagePercent] * 0.01f,
            HealthRegenBonus = gems[GemStat.HealthRegenPercent] * 0.01f,
        };
    }

    /// <summary>
    /// Adds the stat lines of one usable item (ADR-052): Hale Heart and Arcane Lining scale with the item's required level
    /// (<see cref="EnchantScaling"/>), Crit Focus, Swift Hand and Swift Boots add percent points.
    /// </summary>
    private static void AddEnchantStats(ItemRules rules, in ItemSlot slot, ref float hp, ref float mp, ref float crit, ref float attackSpeed, ref float moveSpeed)
    {
        if (slot.Enchantments.PackedLines == 0UL)
        {
            return;
        }

        EnchantmentCatalog enchants = rules.Enchantments;
        int requiredLevel = rules.Items.TryGet(slot.ItemId, out ItemArchetype? def) ? def.RequiredLevel : 1;
        hp += EnchantScaling.Value(EnchantEffect.HealthPerItemLevel, enchants.SumEffect(in slot, EnchantEffect.HealthPerItemLevel), requiredLevel);
        mp += EnchantScaling.Value(EnchantEffect.ManaPerItemLevel, enchants.SumEffect(in slot, EnchantEffect.ManaPerItemLevel), requiredLevel);
        crit += enchants.SumEffect(in slot, EnchantEffect.CritChancePercent) * 0.01f;
        attackSpeed += enchants.SumEffect(in slot, EnchantEffect.AttackSpeedPercent) * 0.01f;
        moveSpeed += enchants.SumEffect(in slot, EnchantEffect.MoveSpeedPercent) * 0.01f;
    }

    private struct StatAccumulator
    {
        public float MaxHealth;
        public float MaxMana;
        public float MaxStamina;
        public float Defense;
        public float MagicResist;
        public float Attack;
        public float SpellPower;
        public float CritChance;
        public float CritDamage;
        public float AttackSpeed;
        public float MoveSpeed;
        public float Evasion;
        public float HealthRegen;
        public float ManaRegen;

        public void Add(StatBlock block, float scale)
        {
            this.MaxHealth += block.MaxHealth * scale;
            this.MaxMana += block.MaxMana * scale;
            this.MaxStamina += block.MaxStamina * scale;
            this.Defense += block.Defense * scale;
            this.MagicResist += block.MagicResist * scale;
            this.Attack += block.Attack * scale;
            this.SpellPower += block.SpellPower * scale;
            this.CritChance += block.CritChance * scale;
            this.CritDamage += block.CritDamage * scale;
            this.AttackSpeed += block.AttackSpeed * scale;
            this.MoveSpeed += block.MoveSpeed * scale;
            this.Evasion += block.Evasion * scale;
            this.HealthRegen += block.HealthRegen * scale;
            this.ManaRegen += block.ManaRegen * scale;
        }
    }
}
