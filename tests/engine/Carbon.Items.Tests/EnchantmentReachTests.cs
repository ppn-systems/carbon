// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>An enchant only rolls on an item where its effect can do something (ADR-052).</summary>
public sealed class EnchantmentReachTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    [Fact]
    public void EveryEnchant_CanWorkOnEveryShippedItemItFits()
    {
        List<string> dead = [];
        foreach (EnchantDefinition enchant in s_rules.Enchantments.All)
        {
            foreach (ItemCatalogEntry entry in s_rules.ItemCatalog.All)
            {
                if (s_rules.Items.TryGet(entry.Id, out ItemArchetype? item) &&
                    EnchantmentCatalog.FitsItem(enchant, item, s_rules.GetItemTier(entry.Id)) &&
                    !CanWork(enchant.Effect, item))
                {
                    dead.Add($"{enchant.Code} on {entry.Code}");
                }
            }
        }

        dead.Should().BeEmpty();
    }

    [Fact]
    public void EveryEffectKind_HasARuleHere()
    {
        ItemArchetype item = s_rules.Items.GetRequired(s_rules.ItemCatalog.ResolveId("iron_sword"));
        foreach (EnchantEffect effect in Enum.GetValues<EnchantEffect>())
        {
            if (effect != EnchantEffect.None)
            {
                FluentActions.Invoking(() => CanWork(effect, item)).Should().NotThrow($"{effect} needs a case");
            }
        }
    }

    // What the game reads for each effect. A new effect kind gets its case here, or the test above fails.
    private static bool CanWork(EnchantEffect effect, ItemArchetype item) => effect switch
    {
        EnchantEffect.WeaponDamagePercent or EnchantEffect.AttackSpeedPercent or EnchantEffect.CritChancePercent or
            EnchantEffect.BleedChancePercent or EnchantEffect.LifestealPercent or EnchantEffect.ManaOnHit or
            EnchantEffect.BeastBanePercent or EnchantEffect.UndeadBanePercent or EnchantEffect.ElementalBanePercent or
            EnchantEffect.ExecuteDamagePercent => item.Category == ItemCategory.Weapon,
        EnchantEffect.ProjectileSpeedPercent => item.ProjectileSpeed > 0f,
        EnchantEffect.ArmorPercent => item.ArmorDefense > 0f,

        // Read from everything worn, whatever the piece itself gives.
        EnchantEffect.HealthPerItemLevel or EnchantEffect.ManaPerItemLevel or EnchantEffect.ThornsPercent or
            EnchantEffect.MoveSpeedPercent or EnchantEffect.PoisonWardPercent or EnchantEffect.BurnWardPercent or
            EnchantEffect.FrostWardPercent or EnchantEffect.StaminaRegenPercent or EnchantEffect.StaminaCostPercent =>
            item.EquipSlot != EquipmentSlotKind.None,
        EnchantEffect.HarvestDamagePercent or EnchantEffect.FloraHarvestPercent or EnchantEffect.MineralHarvestPercent or
            EnchantEffect.BonusYieldChancePercent or EnchantEffect.ToolStaminaPercent or EnchantEffect.RareFindChancePercent =>
            item.Category == ItemCategory.Tool,
        EnchantEffect.DurabilityLossPercent or EnchantEffect.SelfRepairPerMinute => item.MaxDurability > 0f,
        EnchantEffect.None => throw new ArgumentOutOfRangeException(nameof(effect), effect, "not an effect"),
        _ => throw new ArgumentOutOfRangeException(nameof(effect), effect, "no rule for this effect"),
    };
}
