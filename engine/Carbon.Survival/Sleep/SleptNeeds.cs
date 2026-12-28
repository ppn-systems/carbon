// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Survival.Components;
using Carbon.Survival.Config;

namespace Carbon.Survival.Sleep;

/// <summary>What a night slept through does to the needs of the sleeper (ADR-200 D8), at the rates of the config.</summary>
public static class SleptNeeds
{
    /// <summary>
    /// Passes <paramref name="seconds"/> of sleep: hunger falls at a sleeper's rate, rest is full, and poison and
    /// memories run down. Nobody starves in their sleep.
    /// </summary>
    public static void Pass(ref NeedsComponent needs, NeedsConfig config, float seconds)
    {
        ArgumentNullException.ThrowIfNull(config);
        float drain = config.FoodDecayPerMinute * config.FoodActivity.For(NeedsActivity.Sleeping) * (seconds / 60f);
        needs.Food = Math.Clamp(needs.Food - drain, 0f, needs.FoodMax);
        needs.Rest = needs.RestMax;
        needs.Hunger = config.ClassifyHunger(needs.FoodFraction);
        needs.Fatigue = config.ClassifyRest(needs.RestFraction);
        needs.PoisonRemainingSeconds = MathF.Max(0f, needs.PoisonRemainingSeconds - seconds);
        needs.StarvationTimer = 0f;
        for (int i = 0; i < NeedsComponent.MoodMemoryCapacity; i++)
        {
            MoodMemory memory = needs.Memories[i];
            if (memory.IsActive)
            {
                float left = memory.RemainingSeconds - seconds;
                needs.Memories[i] = left > 0f ? memory with { RemainingSeconds = left } : default;
            }
        }
    }
}
