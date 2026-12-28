// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Survival.Components;
using Carbon.Survival.Config;
using Carbon.Survival.Sleep;
using FluentAssertions;
using Xunit;

namespace Carbon.Survival.Tests;

/// <summary>ADR-200 D8: what a night slept through does to the needs of the sleeper.</summary>
public sealed class SleptNeedsTests
{
    private static readonly NeedsConfig s_config = new();

    [Fact]
    public void Pass_DrainsFoodAtASleepersRate_FillsRestAndRunsPoisonDown()
    {
        NeedsComponent needs = NeedsComponent.CreateFull(s_config);
        needs.Rest = 1f;
        needs.PoisonRemainingSeconds = 500f;

        SleptNeeds.Pass(ref needs, s_config, 200f);

        float drain = s_config.FoodDecayPerMinute * s_config.FoodActivity.For(NeedsActivity.Sleeping) * (200f / 60f);
        drain.Should().BeGreaterThan(0f);
        needs.Food.Should().BeApproximately(needs.FoodMax - drain, 0.001f);
        needs.Rest.Should().Be(needs.RestMax);
        needs.PoisonRemainingSeconds.Should().Be(300f);
    }

    [Fact]
    public void Pass_OnAnEmptyStomach_StarvesNobody()
    {
        NeedsComponent needs = NeedsComponent.CreateFull(s_config);
        needs.Food = 0.1f;
        needs.StarvationTimer = 3f;

        SleptNeeds.Pass(ref needs, s_config, 275f);

        needs.Food.Should().Be(0f);
        needs.StarvationTimer.Should().Be(0f);
    }
}
