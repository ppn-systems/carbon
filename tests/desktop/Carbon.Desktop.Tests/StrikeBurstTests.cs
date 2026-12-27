// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Desktop.Abstractions.World.Combat;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Which burst the strike of an announced attack shows (ADR-158).</summary>
public sealed class StrikeBurstTests
{
    [Theory]
    [InlineData(AttackKind.Melee, 3.1416f, false, StrikeBurst.Ground)]
    [InlineData(AttackKind.Melee, 0.9f, false, StrikeBurst.None)]
    [InlineData(AttackKind.Spell, 0f, false, StrikeBurst.Hands)]
    [InlineData(AttackKind.Projectile, 0f, true, StrikeBurst.Bow)]
    [InlineData(AttackKind.Projectile, 0f, false, StrikeBurst.None)]
    [InlineData(AttackKind.Leap, 0f, false, StrikeBurst.None)]
    public void A_strike_bursts_as_its_way_says(AttackKind kind, float halfAngle, bool drawsBow, StrikeBurst burst) =>
        StrikeBursts.Of(Struck(kind, halfAngle, 0f), drawsBow).Should().Be(burst);

    [Theory]
    [InlineData(null, StrikeBurst.None)]
    [InlineData(0.2f, StrikeBurst.Hands)]
    [InlineData(0.24f, StrikeBurst.None)]
    public void A_burst_lasts_from_the_strike_for_a_quarter_of_a_second(float? sinceStrike, StrikeBurst burst) =>
        StrikeBursts.Of(Struck(AttackKind.Spell, 0f, sinceStrike), drawsBow: false).Should().Be(burst);

    private static AttackPhaseView Struck(AttackKind kind, float halfAngle, float? sinceStrike) => new(
        kind,
        AttackPhase.Active,
        0f,
        Vector2.Zero,
        Vector2.UnitY,
        64f,
        halfAngle,
        AttackAreaShape.Cone,
        0,
        0.1f,
        sinceStrike);
}
