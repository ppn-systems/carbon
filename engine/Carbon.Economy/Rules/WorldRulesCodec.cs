// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Contracts.Common.Seasons;
using Carbon.Economy.Seasons;

namespace Carbon.Economy.Rules;

/// <summary>
/// The rules as words: what <c>world.ini</c> keeps and the launcher hands to the host. A key that is not given stands for
/// the standard value; a word that is not on the list refuses the whole.
/// </summary>
public static class WorldRulesCodec
{
    /// <summary>The key of how hard the world is.</summary>
    public const string DifficultyKey = "difficulty";
    /// <summary>The key of the rate of SM and TN.</summary>
    public const string PowerRateKey = "power_rate";
    /// <summary>The key of the rate things grow at.</summary>
    public const string GrowthRateKey = "growth_rate";
    /// <summary>The key of the rate skills are trained at.</summary>
    public const string TrainingRateKey = "training_rate";
    /// <summary>The key of the festival.</summary>
    public const string FestivalKey = "festival";

    /// <summary>The word of the festival that follows the calendar.</summary>
    public const string Calendar = "calendar";

    private static readonly string[] s_difficulties = ["relaxed", "standard", "harsh", "one_life"];

    /// <summary>Gets every key with its value, in the order they are written.</summary>
    public static IReadOnlyList<(string Key, string Value)> Write(WorldRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return
        [
            (DifficultyKey, s_difficulties[(int)rules.Difficulty]),
            (PowerRateKey, rules.PowerRate.ToString(CultureInfo.InvariantCulture)),
            (GrowthRateKey, rules.GrowthRate.ToString(CultureInfo.InvariantCulture)),
            (TrainingRateKey, rules.TrainingRate.ToString(CultureInfo.InvariantCulture)),
            (FestivalKey, rules.Festival is { } season ? SeasonCodes.Of(season) : Calendar),
        ];
    }

    /// <summary>Reads the rules from what <paramref name="value"/> gives for each key.</summary>
    /// <param name="value">The word of a key, or <see langword="null"/> where it says nothing.</param>
    /// <param name="rules">The rules; <see cref="WorldRules.Standard"/> when refused.</param>
    /// <param name="refusal">The first word that is not on its list.</param>
    public static bool TryRead(Func<string, string?> value, out WorldRules rules, out WorldRuleRefusal refusal)
    {
        ArgumentNullException.ThrowIfNull(value);
        rules = WorldRules.Standard;
        refusal = default;

        Difficulty difficulty = WorldRules.Standard.Difficulty;
        SeasonKind? festival = null;
        if (value(DifficultyKey) is { } word)
        {
            int index = Array.FindIndex(s_difficulties, known => Same(known, word));
            if (index < 0)
            {
                refusal = new(DifficultyKey, s_difficulties, word);
                return false;
            }

            difficulty = (Difficulty)index;
        }

        if (value(FestivalKey) is { } asked && !Same(asked, Calendar))
        {
            if (!SeasonCodes.TryParse(asked, out SeasonKind season))
            {
                refusal = new(FestivalKey, Festivals(), asked);
                return false;
            }

            festival = season;
        }

        if (!TryRate(value, PowerRateKey, WorldRules.PowerRates, out int power, ref refusal) ||
            !TryRate(value, GrowthRateKey, WorldRules.GrowthRates, out int growth, ref refusal) ||
            !TryRate(value, TrainingRateKey, WorldRules.TrainingRates, out int training, ref refusal))
        {
            return false;
        }

        rules = new WorldRules
        {
            Difficulty = difficulty,
            PowerRate = power,
            GrowthRate = growth,
            TrainingRate = training,
            Festival = festival,
        };
        return true;
    }

    private static bool TryRate(
        Func<string, string?> value, string key, IReadOnlyList<int> rates, out int rate, ref WorldRuleRefusal refusal)
    {
        rate = 1;
        if (value(key) is not { } word)
        {
            return true;
        }

        bool parsed = int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out rate);
        string[] offered = new string[rates.Count];
        for (int i = 0; i < offered.Length; i++)
        {
            if (parsed && rates[i] == rate)
            {
                return true;
            }

            offered[i] = rates[i].ToString(CultureInfo.InvariantCulture);
        }

        refusal = new(key, offered, word);
        return false;
    }

    private static string[] Festivals()
    {
        SeasonKind[] seasons = Enum.GetValues<SeasonKind>();
        string[] words = new string[seasons.Length + 1];
        words[0] = Calendar;
        for (int i = 0; i < seasons.Length; i++)
        {
            words[i + 1] = SeasonCodes.Of(seasons[i]);
        }

        return words;
    }

    private static bool Same(string known, string word) => string.Equals(known, word.Trim(), StringComparison.OrdinalIgnoreCase);
}
