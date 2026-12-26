// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Survival.Stamina;

namespace Carbon.Host.Tests;

/// <summary>Stamina tuning with round numbers for ADR-033 behaviour tests (not the shipped <c>stamina.json</c>).</summary>
internal static class StaminaTestConfig
{
    public const float BareHandCost = 3f;
    public const float MeleeCost = 7f;
    public const float ToolCost = 9f;
    public const float RangedCost = 5f;
    public const float WoodAxeCost = 11f;
    public const float SprintDrainPerSecond = 15f;
    public const float BuildWorkPerSecond = 6f;
    public const float RegenStill = 6f;
    public const float RegenMoving = 2f;
    public const float RegenDelaySeconds = 1.5f;
    public const float ExhaustedRecoverFraction = 0.5f;
    public const float TiredScale = 0.5f;
    public const float StarvingScale = 0.2f;

    /// <summary>
    /// Free swings, for tests of other systems that need an uninterrupted fight (ADR-033 would otherwise pause a
    /// bare-handed level-1 fighter, and the monster would win).
    /// </summary>
    public static StaminaConfig CreateWithFreeSwings() => new()
    {
        SprintDrainPerSecond = SprintDrainPerSecond,
        RegenDelaySeconds = RegenDelaySeconds,
        RegenPerSecondStill = RegenStill,
        RegenPerSecondMoving = RegenMoving,
        ExhaustedRecoverFraction = ExhaustedRecoverFraction,
        MinimumRegenScale = 0.1f,
        FatigueRegenScale = new() { Tired = 1f, VeryTired = 1f, Exhausted = 1f },
        HungerRegenScale = new() { Hungry = 1f, UrgentlyHungry = 1f, Starving = 1f },
        SwingCosts = new() { BareHand = 0f, Melee = 0f, Tool = 0f, Ranged = 0f, Spell = 0f },
    };

    public static StaminaConfig Create(Dictionary<string, float>? itemSwingCosts = null) => new()
    {
        SprintDrainPerSecond = SprintDrainPerSecond,
        RegenDelaySeconds = RegenDelaySeconds,
        RegenPerSecondStill = RegenStill,
        RegenPerSecondMoving = RegenMoving,
        RestingRegenMultiplier = 2f,
        ExhaustedRecoverFraction = ExhaustedRecoverFraction,
        MinimumRegenScale = 0.1f,
        FatigueRegenScale = new() { Tired = TiredScale, VeryTired = 0.25f, Exhausted = 0.2f },
        HungerRegenScale = new() { Hungry = 0.5f, UrgentlyHungry = 0.25f, Starving = StarvingScale },
        SwingCosts = new() { BareHand = BareHandCost, Melee = MeleeCost, Tool = ToolCost, Ranged = RangedCost, Spell = 0f },
        ItemSwingCosts = itemSwingCosts ?? new Dictionary<string, float> { ["wood_axe"] = WoodAxeCost },
        BuildWorkPerSecond = BuildWorkPerSecond,
    };
}
