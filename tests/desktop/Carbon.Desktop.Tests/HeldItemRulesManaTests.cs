// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client refuses a shot for mana exactly where the server does.</summary>
public sealed class HeldItemRulesManaTests
{
    [Fact]
    public void IsShortOfMana_TrainedCaster_IsAskedTheCostTheServerCharges()
    {
        ItemArchetype staff = System.Linq.Enumerable.First(ItemRules.LoadShippedDefaults().Items.All.ToArray(), static a => a.ProjectileSpeed > 0f && a.AttackManaCost > 0f);
        CharacterProgressionState untrained = new();
        CharacterProgressionState trained = new();
        trained.SetSkillRank(SkillCatalog.ArcaneFocusId, 3);
        float cost = SkillMasteryPolicy.EvaluateRanged(staff, SkillBookCatalog.Embedded, trained).ShotManaCost(staff.AttackManaCost);

        cost.Should().BeLessThan(staff.AttackManaCost);
        HeldItemRules.IsShortOfMana(staff, SkillBookCatalog.Embedded, trained, cost).Should().BeFalse();
        HeldItemRules.IsShortOfMana(staff, SkillBookCatalog.Embedded, trained, cost - 0.1f).Should().BeTrue();
        HeldItemRules.IsShortOfMana(staff, SkillBookCatalog.Embedded, untrained, cost).Should().BeTrue();
    }
}
