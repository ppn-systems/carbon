// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;
using Carbon.Items.Catalog.Tools;

namespace Carbon.Items.Tests;

/// <summary>ADR-035: the one wear rule. Iron sword: 200 max (250 at +5), so 10 % is 20 (25 enhanced).</summary>
public sealed class DurabilityWearTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    [Fact]
    public void Apply_StepAboveZero_LowersDurabilityOnly()
    {
        DurabilityWearOutcome wear = DurabilityWear.Apply(s_rules, Sword(100f), 1.5f);

        wear.Should().Be(new DurabilityWearOutcome(Sword(98.5f), Changed: true, Broke: false, ReachedCritical: false));
    }

    [Theory]
    [InlineData(1f, 1.5f)]
    [InlineData(1.5f, 1.5f)]
    public void Apply_StepReachingZero_DestroysTheItem(float durability, float loss)
    {
        DurabilityWearOutcome wear = DurabilityWear.Apply(s_rules, Sword(durability), loss);

        wear.Broke.Should().BeTrue("a step that takes durability to 0 or below breaks the item");
        wear.Slot.Should().Be(ItemSlot.Empty, "a broken item no longer exists");
        wear.ReachedCritical.Should().BeFalse("a break is reported as a break, not as a warning");
    }

    [Fact]
    public void Apply_EnhancedItem_BreaksAndWarnsAgainstItsEnhancedMaximum()
    {
        DurabilityWear.Apply(s_rules, Sword(26f, level: 5), 1.5f).ReachedCritical.Should().BeTrue("26 → 24.5 crosses 10 % of 250");
        DurabilityWear.Apply(s_rules, Sword(21f, level: 5), 1.5f).ReachedCritical.Should().BeFalse("21 is already below the enhanced 10 %");
        DurabilityWear.Apply(s_rules, Sword(1f, level: 10), 1.5f).Broke.Should().BeTrue("enhancement does not protect from breaking");
    }

    [Theory]
    [InlineData(21f, true)]
    [InlineData(20.5f, true)]
    [InlineData(20f, false)]
    [InlineData(19f, false)]
    public void Apply_CriticalShare_IsReportedOnlyOnTheStepThatCrossesIt(float durability, bool expected) =>
        DurabilityWear.Apply(s_rules, Sword(durability), 1f).ReachedCritical.Should().Be(expected);

    // ADR-142: "repair it" is not said of an item nobody can repair; the break is still told.
    [Fact]
    public void Apply_ItemThatCannotBeRepaired_IsNotWarnedButStillBreaks()
    {
        uint can = s_rules.ItemCatalog.ResolveId("watering_can");

        DurabilityWear.Apply(s_rules, new ItemSlot(can, 1, Durability: 3f), 1f).ReachedCritical.Should().BeFalse("3 → 2 crosses 10 % of 20");
        DurabilityWear.Apply(s_rules, new ItemSlot(can, 1, Durability: 1f), 1f).Broke.Should().BeTrue();
    }

    [Fact]
    public void Apply_ItemWithoutDurabilityOrNoLoss_ChangesNothing()
    {
        ItemSlot logs = new(StarterGameCatalog.WoodLog, 5);

        DurabilityWear.Apply(s_rules, logs, 3f).Should().Be(new DurabilityWearOutcome(logs, false, false, false));
        DurabilityWear.Apply(s_rules, Sword(50f), 0f).Changed.Should().BeFalse();
        DurabilityWear.Apply(s_rules, ItemSlot.Empty, 3f).Changed.Should().BeFalse();
    }

    private static ItemSlot Sword(float durability, byte level = 0) =>
        new(StarterGameCatalog.IronSword, 1, InstanceId: 3, Durability: durability, UpgradeLevel: level);
}
