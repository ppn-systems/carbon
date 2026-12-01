// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Desktop.Rendering.Hud.Inventory;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt #9: tier 2+ items get an accent radial glow behind their icon, under the enhancement fill.</summary>
public sealed class ItemTierBackdropTests
{
    private static readonly ColorRgba s_accent = new(34, 211, 238, 255);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void TryGetColors_TierBelowTwo_DrawsNothing(byte tier)
    {
        bool draws = ItemTierBackdrop.TryGetColors(tier, s_accent, out _, out _);

        draws.Should().BeFalse();
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void TryGetColors_TierTwoOrMore_FadesAccentFromAlpha70ToZero(byte tier)
    {
        bool draws = ItemTierBackdrop.TryGetColors(tier, s_accent, out ColorRgba inner, out ColorRgba outer);

        draws.Should().BeTrue();
        inner.Should().Be(new ColorRgba(34, 211, 238, 70));
        outer.Should().Be(new ColorRgba(34, 211, 238, 0));
        ItemTierBackdrop.RadiusShare.Should().Be(0.48f);
    }

    [Theory]
    [InlineData("HotbarWidget.cs")]
    [InlineData("InventoryModalWidget.cs")]
    public void SlotRender_DrawsBackdropBeforeGearIconAndFrame(string widgetFile)
    {
        string repoRoot = DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory);
        string source = File.ReadAllText(Path.Combine(repoRoot, "desktop", "Carbon.Desktop.Rendering", "Hud", "Inventory", widgetFile));

        int backdrop = source.IndexOf("ItemTierBackdrop.Draw(", StringComparison.Ordinal);
        int icon = source.IndexOf("GearIcon.Draw(batch, itemArt", StringComparison.Ordinal);
        int frame = source.IndexOf("EnhancementSlotDecor.DrawFrame(", StringComparison.Ordinal);

        backdrop.Should().BeGreaterThan(0, "the slot render path draws the tier backdrop");
        icon.Should().BeGreaterThan(backdrop, "the icon (with its forge sheen and enchant aura) goes over the backdrop");
        frame.Should().BeGreaterThan(icon, "the forge corner frame and badge go on top");
        source.Should().NotContain("EnhancementSlotDecor.DrawFill(", "prompt #19: the item carries the forge effect, not a slot fill");
    }
}
