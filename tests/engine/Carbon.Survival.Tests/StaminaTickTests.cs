// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Survival.Components;
using Carbon.Survival.Stamina;
using FluentAssertions;
using Xunit;

namespace Carbon.Survival.Tests;

/// <summary>Shared <see cref="StaminaTick.Step"/> behavior (ADR-032, ADR-033, audit DUP-5).</summary>
public sealed class StaminaTickTests
{
    private const float Dt = 0.5f;

    private static StaminaConfig CreateConfig() => StaminaConfig.LoadFromJson(
        """
        {
          "sprintDrainPerSecond": 20, "swimDrainPerSecond": 5, "regenDelaySeconds": 1,
          "regenPerSecondStill": 10, "regenPerSecondMoving": 5, "restingRegenMultiplier": 2,
          "exhaustedRecoverFraction": 0.25, "minimumRegenScale": 0.25,
          "fatigueRegenScale": { "tired": 0.5, "veryTired": 0.5, "exhausted": 0.5 },
          "hungerRegenScale": { "hungry": 0.5, "urgentlyHungry": 0.5, "starving": 0.5 },
          "swingCosts": { "bareHand": 2, "melee": 5, "tool": 5, "ranged": 4, "spell": 0 },
          "itemSwingCosts": {}, "buildWorkPerSecond": 4
        }
        """);

    [Fact]
    public void Step_MovingAndWantsSprintInWater_PrefersSprintOverSwim()
    {
        StaminaMeter meter = new(100f);
        StaminaConfig config = CreateConfig();

        StaminaTickOutcome result = StaminaTick.Step(ref meter, config, new StaminaTickInput(
            Dt, MaxStamina: 100f, WantsSprint: true, IsSwimming: true, IsMoving: true,
            IsResting: false, RestState.Rested, HungerState.Fed));

        result.Should().Be(new StaminaTickOutcome(IsSprinting: true, IsSwimStroking: false, IsDrained: true));
        meter.Current.Should().Be(90f);
    }

    [Fact]
    public void Step_SwimmingAndMovingWithoutSprint_DrainsSwimRate()
    {
        StaminaMeter meter = new(100f);
        StaminaConfig config = CreateConfig();

        StaminaTickOutcome result = StaminaTick.Step(ref meter, config, new StaminaTickInput(
            1f, MaxStamina: 100f, WantsSprint: false, IsSwimming: true, IsMoving: true,
            IsResting: false, RestState.Rested, HungerState.Fed));

        result.Should().Be(new StaminaTickOutcome(IsSprinting: false, IsSwimStroking: true, IsDrained: true));
        meter.Current.Should().Be(95f);
    }

    [Fact]
    public void Step_NotDraining_RegeneratesWithStatusMultiplier()
    {
        StaminaMeter meter = new(50f);
        StaminaConfig config = CreateConfig();

        StaminaTickOutcome result = StaminaTick.Step(ref meter, config, new StaminaTickInput(
            1f, MaxStamina: 100f, WantsSprint: false, IsSwimming: false, IsMoving: false,
            IsResting: false, RestState.Rested, HungerState.Fed, StatusRegenMultiplier: 0.5f));

        result.Should().Be(new StaminaTickOutcome(IsSprinting: false, IsSwimStroking: false, IsDrained: false));
        meter.Current.Should().Be(55f);
    }

    [Fact]
    public void Step_Dead_DoesNotDrainOrRegenerate()
    {
        StaminaMeter meter = new(40f);
        StaminaConfig config = CreateConfig();

        StaminaTickOutcome result = StaminaTick.Step(ref meter, config, new StaminaTickInput(
            1f, MaxStamina: 100f, WantsSprint: true, IsSwimming: true, IsMoving: true,
            IsResting: true, RestState.Rested, HungerState.Fed, IsDead: true));

        result.Should().Be(default(StaminaTickOutcome));
        meter.Current.Should().Be(40f);
    }
}
