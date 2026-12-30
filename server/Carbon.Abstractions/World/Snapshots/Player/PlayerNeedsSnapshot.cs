// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Vitals;

namespace Carbon.Abstractions.World.Snapshots.Player;

/// <summary>
/// Survival needs of the local player carried inside <see cref="PlayerStatsSnapshot"/>.
/// </summary>
/// <param name="Food">Current food level.</param>
/// <param name="MaxFood">Food capacity.</param>
/// <param name="HungerState">Hunger state byte (0 Fed, 1 Hungry, 2 UrgentlyHungry, 3 Starving).</param>
/// <param name="Malnutrition">Malnutrition severity, 0..1.</param>
/// <param name="Mood">Mood, 0..100.</param>
/// <param name="FoodPoisoned">Whether the player has food poisoning.</param>
/// <param name="EatProgress">Meal progress 0..1, or negative when not eating.</param>
/// <param name="Rest">Current rest level (ADR-018).</param>
/// <param name="MaxRest">Rest capacity.</param>
/// <param name="RestState">Rest state byte (0 Rested, 1 Tired, 2 VeryTired, 3 Exhausted).</param>
/// <param name="RestMode">How the player is resting.</param>
public readonly record struct PlayerNeedsSnapshot(
    float Food,
    float MaxFood,
    byte HungerState,
    float Malnutrition,
    float Mood,
    bool FoodPoisoned,
    float EatProgress,
    float Rest = 0f,
    float MaxRest = 0f,
    byte RestState = 0,
    RestMode RestMode = RestMode.None);
