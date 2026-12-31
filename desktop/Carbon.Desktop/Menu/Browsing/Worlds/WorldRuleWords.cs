// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Common.Seasons;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Economy.Rules;

namespace Carbon.Desktop.Menu.Browsing.Worlds;

/// <summary>The rules of a world as the player reads them. Every call builds its text anew.</summary>
internal static class WorldRuleWords
{
    /// <summary>The rule and what it is set to.</summary>
    public static string Choice(WorldRules rules, WorldRule rule) => $"{Name(rule)}: {Value(rules, rule)}";

    /// <summary>One sentence of what the chosen value does.</summary>
    public static string About(WorldRules rules, WorldRule rule) => rule switch
    {
        WorldRule.Difficulty => GameText.Get(rules.Difficulty switch
        {
            Difficulty.Relaxed => "rules.about.relaxed",
            Difficulty.Harsh => "rules.about.harsh",
            Difficulty.Standard => "rules.about.standard",
            Difficulty.OneLife => "rules.about.one_life",
            _ => "rules.about.standard",
        }),
        WorldRule.Power => Rated("rules.about.power_usual", "rules.about.power", rules.PowerRate),
        WorldRule.Growth => Rated("rules.about.growth_usual", "rules.about.growth", rules.GrowthRate),
        WorldRule.Training => Rated("rules.about.training_usual", "rules.about.training", rules.TrainingRate),
        WorldRule.Festival => GameText.Get(rules.Festival switch
        {
            null => "rules.about.calendar",
            SeasonKind.None => "rules.about.no_festival",
            SeasonKind.Tet or SeasonKind.HungKings or SeasonKind.MidAutumn or SeasonKind.Halloween or SeasonKind.Christmas or _ =>
                "rules.about.festival",
        }),
        _ => throw new ArgumentOutOfRangeException(nameof(rule)),
    };

    /// <summary>What differs from the game as it is, a few words each; nothing for the standard rules.</summary>
    public static string Differences(WorldRules rules)
    {
        List<string> words = [];
        if (rules.Difficulty != WorldRules.Standard.Difficulty)
        {
            words.Add(Value(rules, WorldRule.Difficulty));
        }

        if (rules.PowerRate != 1)
        {
            words.Add(Rated("rules.short.power", rules.PowerRate));
        }

        if (rules.GrowthRate != 1)
        {
            words.Add(Rated("rules.short.growth", rules.GrowthRate));
        }

        if (rules.TrainingRate != 1)
        {
            words.Add(Rated("rules.short.training", rules.TrainingRate));
        }

        if (rules.Festival is { } festival)
        {
            words.Add(festival == SeasonKind.None ? GameText.Get("rules.short.no_festival") : Festival(festival));
        }

        return string.Join(" · ", words);
    }

    /// <summary>The rules in a few words, for the row of the form.</summary>
    public static string Summary(WorldRules rules)
    {
        string differences = Differences(rules);
        return differences.Length == 0 ? Value(rules, WorldRule.Difficulty) : differences;
    }

    private static string Name(WorldRule rule) => GameText.Get(rule switch
    {
        WorldRule.Difficulty => "rules.difficulty",
        WorldRule.Power => "rules.power",
        WorldRule.Growth => "rules.growth",
        WorldRule.Training => "rules.training",
        WorldRule.Festival => "rules.festival",
        _ => throw new ArgumentOutOfRangeException(nameof(rule)),
    });

    private static string Value(WorldRules rules, WorldRule rule) => rule switch
    {
        WorldRule.Difficulty => GameText.Get(rules.Difficulty switch
        {
            Difficulty.Relaxed => "rules.value.relaxed",
            Difficulty.Harsh => "rules.value.harsh",
            Difficulty.Standard => "rules.value.standard",
            Difficulty.OneLife => "rules.value.one_life",
            _ => "rules.value.standard",
        }),
        WorldRule.Power => Rated("rules.value.rate", rules.PowerRate),
        WorldRule.Growth => Rated("rules.value.rate", rules.GrowthRate),
        WorldRule.Training => Rated("rules.value.rate", rules.TrainingRate),
        WorldRule.Festival => rules.Festival switch
        {
            null => GameText.Get("rules.value.calendar"),
            SeasonKind.None => GameText.Get("rules.value.no_festival"),
            SeasonKind.Tet or SeasonKind.HungKings or SeasonKind.MidAutumn or SeasonKind.Halloween or SeasonKind.Christmas or _ =>
                Festival(rules.Festival.Value),
        },
        _ => throw new ArgumentOutOfRangeException(nameof(rule)),
    };

    private static string Festival(SeasonKind season) => GameText.Get(season switch
    {
        SeasonKind.Tet => "season.name.tet",
        SeasonKind.HungKings => "season.name.hung_kings",
        SeasonKind.MidAutumn => "season.name.mid_autumn",
        SeasonKind.Halloween => "season.name.halloween",
        SeasonKind.Christmas => "season.name.christmas",
        SeasonKind.None => "season.name.none",
        _ => "season.name.none",
    });

    private static string Rated(string usual, string faster, int rate) => rate == 1 ? GameText.Get(usual) : Rated(faster, rate);

    private static string Rated(string key, int rate) => GameText.Format(key, new TextArg("rate", rate));
}
