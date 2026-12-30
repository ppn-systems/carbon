// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Components;
using Carbon.Combat.Statuses;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

/// <summary>What a damage pulse takes: the amount, the floor of a non-lethal effect and the invulnerable body.</summary>
public sealed class StatusPulseRuleTests
{
    [Theory]
    [InlineData(10f, false, true, 50f, 0f, 0f, 10f)]
    [InlineData(80f, false, true, 50f, 0f, 0f, 50f)]
    [InlineData(80f, false, false, 50f, 0f, 0f, 49f)]
    [InlineData(80f, false, false, 0.5f, 0f, 0f, 0f)]
    [InlineData(10f, false, true, 0f, 0f, 0f, 0f)]
    [InlineData(0.1f, true, true, 50f, 0f, 0f, 10f)]
    [InlineData(0.1f, true, true, 100f, 500f, 30f, 30f)]
    [InlineData(0.1f, true, true, 100f, 200f, 30f, 20f)]
    public void HealthTaken_ByAmountLethalityAndPercent_IsWhatTheRuleSays(
        float magnitude, bool percent, bool lethal, float current, float percentBase, float cap, float taken)
    {
        StatusPulseEvent pulse = new(Entity.Null, Entity.Null, 1U, magnitude, lethal, IsPercentMaxHealth: percent, Cap: cap);
        HealthComponent health = new(current, 100f);

        StatusPulseRule.HealthTaken(in pulse, in health, percentBase, CrowdControlMask.None).Should().BeApproximately(taken, 0.001f);
    }

    [Fact]
    public void HealthTaken_FromAnInvulnerableBody_IsNothing()
    {
        StatusPulseEvent pulse = new(Entity.Null, Entity.Null, 1U, 10f);
        HealthComponent health = new(50f, 100f);

        StatusPulseRule.HealthTaken(in pulse, in health, 0f, CrowdControlMask.Invulnerable).Should().Be(0f);
    }
}
