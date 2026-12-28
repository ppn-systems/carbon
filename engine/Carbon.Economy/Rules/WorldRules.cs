// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Common.Seasons;

namespace Carbon.Economy.Rules;

/// <summary>
/// The rules of a singleplayer world (ADR-202 D1): one difficulty, three rates and a festival, each from a fixed list. A
/// server, and a world that says nothing, runs on <see cref="Standard"/>.
/// </summary>
public sealed record WorldRules
{
    /// <summary>Gets the game as it is.</summary>
    public static WorldRules Standard { get; } = new();

    /// <summary>Gets the rates SM and TN may come at.</summary>
    public static IReadOnlyList<int> PowerRates { get; } = [1, 2, 5];

    /// <summary>Gets the rates crops, trees and props may grow at.</summary>
    public static IReadOnlyList<int> GrowthRates { get; } = [1, 2, 4];

    /// <summary>Gets the rates a skill training may run at.</summary>
    public static IReadOnlyList<int> TrainingRates { get; } = [1, 2, 5];

    /// <summary>Gets how hard the world is.</summary>
    public Difficulty Difficulty
    {
        get;
        init => field = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    } = Difficulty.Standard;

    /// <summary>Gets a value indicating whether a death ends the life of a character for good (ADR-202 D8).</summary>
    public bool IsOneLife => this.Difficulty == Difficulty.OneLife;

    /// <summary>Gets a value indicating whether the world may have cheats and creative mode; one life never does.</summary>
    public bool AllowsCheats => !this.IsOneLife;

    /// <summary>
    /// Whether a world made with these rules may go on with <paramref name="next"/>: one life is chosen when a world is
    /// made, so it is neither taken up nor given up later (ADR-202 D8).
    /// </summary>
    public bool CanBecome(WorldRules next)
    {
        ArgumentNullException.ThrowIfNull(next);
        return this.IsOneLife == next.IsOneLife;
    }

    /// <summary>Gets what SM and TN are multiplied by.</summary>
    public int PowerRate
    {
        get;
        init => field = Allowed(PowerRates, value);
    } = 1;

    /// <summary>Gets how many times faster things grow.</summary>
    public int GrowthRate
    {
        get;
        init => field = Allowed(GrowthRates, value);
    } = 1;

    /// <summary>Gets how many times faster a skill is trained.</summary>
    public int TrainingRate
    {
        get;
        init => field = Allowed(TrainingRates, value);
    } = 1;

    /// <summary>
    /// Gets the festival the world holds: <see langword="null"/> follows the calendar, <see cref="SeasonKind.None"/> holds
    /// none.
    /// </summary>
    public SeasonKind? Festival
    {
        get;
        init => field = value is not { } season || Enum.IsDefined(season) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    private static int Allowed(IReadOnlyList<int> rates, int value)
    {
        for (int i = 0; i < rates.Count; i++)
        {
            if (rates[i] == value)
            {
                return value;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(value), value, "Not a rate the rules offer.");
    }
}
