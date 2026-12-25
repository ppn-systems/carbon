// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.Binding;

/// <summary>Every way a number of words can be laid on the forms of a command.</summary>
internal static class FormMatcher
{
    /// <summary>
    /// Gets the ways, the forms in their order and, within a form, leaving out an earlier argument first. A way whose
    /// fixed words are not the typed ones is none.
    /// </summary>
    public static List<FormMatch> Match(CommandGrammar grammar, string[] words)
    {
        List<FormMatch> matches = [];
        foreach (CommandParameter[] form in grammar.Forms)
        {
            AddMatches(matches, form, words);
        }

        return matches;
    }

    private static void AddMatches(List<FormMatch> matches, CommandParameter[] form, string[] words)
    {
        int optionals = 0;
        foreach (CommandParameter parameter in form)
        {
            optionals += parameter.IsOptional ? 1 : 0;
        }

        for (int mask = 0; mask < 1 << optionals; mask++)
        {
            List<CommandParameter> present = new(form.Length);
            int optional = 0;
            bool leftOut = false;
            bool gap = false;
            foreach (CommandParameter parameter in form)
            {
                // The first optional argument is the highest bit, so it is the last to be taken.
                bool taken = !parameter.IsOptional || (mask & (1 << (optionals - 1 - optional++))) != 0;
                if (taken)
                {
                    present.Add(parameter);
                }

                // Apart from the player acted on, what follows an argument that was left out is left out too.
                if (parameter.IsOptional && !parameter.IsSelf)
                {
                    gap |= taken && leftOut;
                    leftOut |= !taken;
                }
            }

            bool takesRest = present.Count > 0 && present[^1].Kind == CommandArgumentKind.Text;
            if (gap || (takesRest ? words.Length < present.Count : words.Length != present.Count))
            {
                continue;
            }

            FormMatch match = new(form, present);
            if (KeywordsAgree(match, words))
            {
                matches.Add(match);
            }
        }
    }

    private static bool KeywordsAgree(FormMatch match, string[] words)
    {
        for (int i = 0; i < match.Present.Count; i++)
        {
            CommandParameter parameter = match.Present[i];
            if (parameter.IsKeyword && !string.Equals(parameter.Words[0], words[i], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }
}
