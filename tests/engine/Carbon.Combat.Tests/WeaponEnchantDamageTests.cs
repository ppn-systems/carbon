// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Attacks;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

public sealed class WeaponEnchantDamageTests
{
    [Theory]
    [InlineData(0f, 0f, 10f, 100f)]
    [InlineData(20f, 0f, 100f, 120f)]
    [InlineData(0f, 30f, 24f, 130f)]
    [InlineData(20f, 30f, 24f, 150f)]
    [InlineData(20f, 30f, 25f, 120f)]
    [InlineData(0f, 30f, 100f, 100f)]
    public void Scale_OfAHundredDamageOnATargetOfAHundred_AddsBaneAndBelowAQuarterExecute(float bane, float execute, float health, float expected) =>
        WeaponEnchantDamage.Scale(100f, bane, execute, health, 100f).Should().BeApproximately(expected, 1e-4f);

    [Fact]
    public void Scale_OnATargetWithoutHealth_AddsNoExecute() =>
        WeaponEnchantDamage.Scale(100f, 20f, 30f, 0f, 0f).Should().BeApproximately(120f, 1e-4f);
}
