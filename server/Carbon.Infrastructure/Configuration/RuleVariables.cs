// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Economy.Rules;

namespace Carbon.Infrastructure.Configuration;

/// <summary>
/// The <c>CARBON_SINGLEPLAYER_*</c> variables of the world's rules (ADR-202 D1). A word that is not on its list stops the
/// start.
/// </summary>
internal static class RuleVariables
{
    /// <summary>The rules the variables give, or <see langword="null"/> when none of them is set.</summary>
    public static WorldRules? Read(VariableReader variables)
    {
        bool any = false;
        if (!WorldRulesCodec.TryRead(Word, out WorldRules rules, out WorldRuleRefusal refusal))
        {
            string offered = string.Join(", ", refusal.Offered.Select(static word => $"'{word}'"));
            throw VariableReader.Refusal(NameOf(refusal.Key), $"one of {offered}", refusal.Stood);
        }

        return any ? rules : null;

        string? Word(string key)
        {
            string? word = variables.Text(NameOf(key));
            any |= word is not null;
            return word;
        }
    }

    // Written out in full: the test of the operator's document reads the names from the code.
    private static string NameOf(string key) => key switch
    {
        WorldRulesCodec.DifficultyKey => "CARBON_SINGLEPLAYER_DIFFICULTY",
        WorldRulesCodec.PowerRateKey => "CARBON_SINGLEPLAYER_POWER_RATE",
        WorldRulesCodec.GrowthRateKey => "CARBON_SINGLEPLAYER_GROWTH_RATE",
        WorldRulesCodec.TrainingRateKey => "CARBON_SINGLEPLAYER_TRAINING_RATE",
        WorldRulesCodec.FestivalKey => "CARBON_SINGLEPLAYER_FESTIVAL",
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, "Not a rule."),
    };
}
