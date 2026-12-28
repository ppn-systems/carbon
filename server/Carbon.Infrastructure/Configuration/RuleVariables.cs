// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Economy.Rules;

namespace Carbon.Infrastructure.Configuration;

/// <summary>
/// The <c>CARBON_SINGLEPLAYER_*</c> variables of the world's rules (ADR-202 D1). A word that is not on its list stops the
/// start.
/// </summary>
internal static class RuleVariables
{
    private const string Prefix = "CARBON_SINGLEPLAYER_";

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

    /// <summary>The variable of a rule.</summary>
    private static string NameOf(string key) => Prefix + key.ToUpperInvariant();
}
