// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Crafting.Enchanting;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Economy.Enchanting;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The forge window's odds bar and the light that marks a changed enchantment line.</summary>
public sealed class ForgeWindowPartsTests
{
    [Theory]
    [InlineData(300, 300, 300, 100)]
    [InlineData(333, 333, 334, 0)]
    [InlineData(950, 50, 0, 0)]
    [InlineData(1, 997, 1, 1)]
    public void PartRect_OfEveryOutcome_FillsTheBarWithoutGapOrOverhang(int success, int noChange, int downgrade, int destroy)
    {
        RectangleF bar = new(10f, 20f, 356f, 8f);
        ForgeOdds odds = new(success, noChange, downgrade, destroy);
        float right = bar.X;

        for (int i = 0; i < 4; i++)
        {
            RectangleF part = ForgeOddsBar.PartRect(in bar, odds, i);
            if (part.Width > 0f)
            {
                part.X.Should().Be(right);
                right = part.Right;
            }
        }

        right.Should().Be(bar.Right);
    }

    [Theory]
    [InlineData(false, 90)]
    [InlineData(true, 32)]
    public void LineLight_AfterAnEnchant_StartsDimmerWithReduceFlashesAndFadesAway(bool reduceFlashes, int alpha)
    {
        EnchantingEffects effects = new();
        effects.Play(new EnchantOutcomeView(EnchantError.None, EnchantAction.Enchant, 0, 1, 1, 1));

        ((int)effects.LineLight(1, reduceFlashes).A).Should().Be(alpha);
        effects.LineLight(0, reduceFlashes).A.Should().Be(0, "only the changed line is lit");
        effects.Shake(reduceMotion: false).Should().Be(0f);
        effects.Update(0.4f);
        effects.LineLight(1, reduceFlashes).A.Should().Be(0);
    }

    [Fact]
    public void Shake_AfterARefusalWithReduceMotion_DoesNotMove()
    {
        EnchantingEffects effects = new();
        effects.Play(new EnchantOutcomeView(EnchantError.NotEnoughGold, EnchantAction.Enchant, 0, 0, 0, 0));
        effects.Update(0.02f);

        effects.Shake(reduceMotion: false).Should().NotBe(0f);
        effects.Shake(reduceMotion: true).Should().Be(0f);
    }
}
