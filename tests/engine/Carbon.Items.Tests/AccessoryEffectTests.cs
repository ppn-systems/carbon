// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>Every accessory in the shipped <c>items.json</c> gives something its wearer feels.</summary>
public sealed class AccessoryEffectTests
{
    [Fact]
    public void EveryShippedAccessory_GivesDefenceHealthManaOrLight()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        List<string> dead = [];
        int accessories = 0;
        foreach (ItemCatalogEntry entry in rules.ItemCatalog.All)
        {
            if (!rules.Items.TryGet(entry.Id, out ItemArchetype? item) || item.Category != ItemCategory.Accessory)
            {
                continue;
            }

            accessories++;
            if (item.ArmorDefense <= 0f && item.BonusHealth <= 0f && item.BonusMana <= 0f && !item.Light.EmitsLight)
            {
                dead.Add(entry.Code);
            }
        }

        accessories.Should().BePositive();
        dead.Should().BeEmpty("an accessory without an effect is a wasted craft and a wasted chest find");
    }
}
