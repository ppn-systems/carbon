// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Common.Seasons;
using Carbon.Economy.Rules;

namespace Carbon.Desktop.Menu.Browsing;

/// <summary>What each rule of the page can be, as an index into its choices.</summary>
internal static class WorldRuleChoices
{
    // A difficulty offered only when a world is made (ADR-202) joins the list here, for a new world alone.
    private static readonly Difficulty[] s_difficulties = [Difficulty.Relaxed, Difficulty.Standard, Difficulty.Harsh];

    // By calendar, none, then each festival.
    private static readonly SeasonKind?[] s_festivals =
        [null, SeasonKind.None, SeasonKind.Tet, SeasonKind.HungKings, SeasonKind.MidAutumn, SeasonKind.Halloween, SeasonKind.Christmas];

    public static int Count(WorldRule rule) => rule switch
    {
        WorldRule.Difficulty => s_difficulties.Length,
        WorldRule.Power => WorldRules.PowerRates.Count,
        WorldRule.Growth => WorldRules.GrowthRates.Count,
        WorldRule.Training => WorldRules.TrainingRates.Count,
        WorldRule.Festival => s_festivals.Length,
        _ => throw new ArgumentOutOfRangeException(nameof(rule)),
    };

    public static int IndexOf(WorldRules rules, WorldRule rule) => rule switch
    {
        WorldRule.Difficulty => Array.IndexOf(s_difficulties, rules.Difficulty),
        WorldRule.Power => Find(WorldRules.PowerRates, rules.PowerRate),
        WorldRule.Growth => Find(WorldRules.GrowthRates, rules.GrowthRate),
        WorldRule.Training => Find(WorldRules.TrainingRates, rules.TrainingRate),
        WorldRule.Festival => Array.IndexOf(s_festivals, rules.Festival),
        _ => throw new ArgumentOutOfRangeException(nameof(rule)),
    };

    public static WorldRules With(WorldRules rules, WorldRule rule, int index) => rule switch
    {
        WorldRule.Difficulty => rules with { Difficulty = s_difficulties[index] },
        WorldRule.Power => rules with { PowerRate = WorldRules.PowerRates[index] },
        WorldRule.Growth => rules with { GrowthRate = WorldRules.GrowthRates[index] },
        WorldRule.Training => rules with { TrainingRate = WorldRules.TrainingRates[index] },
        WorldRule.Festival => rules with { Festival = s_festivals[index] },
        _ => throw new ArgumentOutOfRangeException(nameof(rule)),
    };

    private static int Find(IReadOnlyList<int> rates, int rate)
    {
        for (int i = 0; i < rates.Count; i++)
        {
            if (rates[i] == rate)
            {
                return i;
            }
        }

        return 0;
    }
}
