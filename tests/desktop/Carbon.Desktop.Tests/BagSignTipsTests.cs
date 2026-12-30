// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Inventory.Bags;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a sign of the bag's title row says in each state (ADR-188).</summary>
[Collection(GameTextGroup.Name)]
public sealed class BagSignTipsTests : IDisposable
{
    private readonly ILocalizer _previous = GameText.Current;

    public BagSignTipsTests() => GameText.Current = new KeyLocalizer();

    public void Dispose() => GameText.Current = _previous;

    [Theory]
    [InlineData((byte)InventoryButton.Potentials, true, false, "inventory.sign_potential\ninventory.sign_potential_tip")]
    [InlineData((byte)InventoryButton.Potentials, true, true, "inventory.sign_potential\ninventory.sign_potential_tip\ninventory.sign_potential_ready")]
    [InlineData((byte)InventoryButton.Skills, true, false, "inventory.sign_skills\ninventory.sign_skills_tip")]
    [InlineData((byte)InventoryButton.Skills, true, true, "inventory.sign_skills\ninventory.sign_skills_tip\ninventory.sign_skills_training")]
    [InlineData((byte)InventoryButton.Skills, false, false, "inventory.sign_skills\ninventory.sign_skills_tip\nnotice.skills_need_class")]
    [InlineData((byte)InventoryButton.QuickStack, true, false, "inventory.quick_stack\ninventory.sign_quick_stack_tip")]
    [InlineData((byte)InventoryButton.Sort, true, false, "inventory.sort\ninventory.sign_sort_tip")]
    public void ATip_SaysTheNameTheUseAndWhatWaitsOrStops(byte button, bool enabled, bool lit, string expected)
    {
        BagSignTips tips = new();

        tips.Text((InventoryButton)button, new BagSignState(enabled, lit)).Should().Be(expected);
    }
}
