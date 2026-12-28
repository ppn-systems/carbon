// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Rules;

/// <summary>What a difficulty multiplies (ADR-202 D3); 1 leaves a number as the documents have it.</summary>
public sealed record DifficultyNumbers(
    double DeathGoldLost = 1d,
    double HungerRate = 1d,
    double FoodKeeping = 1d,
    double MonsterDamage = 1d,
    double MonsterHealth = 1d,
    double NightCrowd = 1d,
    double RareDrop = 1d)
{
    private static readonly DifficultyNumbers s_relaxed = new(DeathGoldLost: 0d, HungerRate: 0.5d, FoodKeeping: 2d, MonsterDamage: 0.7d);

    private static readonly DifficultyNumbers s_standard = new();

    private static readonly DifficultyNumbers s_harsh = new(
        DeathGoldLost: 1.5d, MonsterDamage: 1.35d, MonsterHealth: 1.3d, NightCrowd: 1.3d, RareDrop: 1.25d);

    /// <summary>Gets the numbers of <paramref name="difficulty"/>.</summary>
    public static DifficultyNumbers Of(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Relaxed => s_relaxed,
        Difficulty.Harsh or Difficulty.OneLife => s_harsh,
        Difficulty.Standard => s_standard,
        _ => s_standard,
    };
}
