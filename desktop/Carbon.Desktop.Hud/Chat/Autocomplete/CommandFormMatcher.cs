// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social.Commands;
using Carbon.Desktop.Hud.Chat.Autocomplete.Sources;

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>Finds which argument of which forms is being typed (ADR-132).</summary>
internal static class CommandFormMatcher
{
    /// <summary>
    /// Gets the ways <paramref name="words"/>, the words typed in full, lie on the forms of <paramref name="shape"/>.
    /// Where some way reads every word as a known value, the ways that do not are left out.
    /// </summary>
    public static List<CommandFormFit> Match(CommandShape shape, IReadOnlyList<string> words, in CommandCompletionContext context)
    {
        List<CommandFormFit> fits = [];
        for (int f = 0; f < shape.Forms.Count; f++)
        {
            Walk(shape.Forms[f], words, 0, 0, isStrict: true, in context, fits);
        }

        if (fits.Exists(static fit => fit.IsStrict))
        {
            _ = fits.RemoveAll(static fit => !fit.IsStrict);
        }

        return fits;
    }

    private static void Walk(
        CommandForm form,
        IReadOnlyList<string> words,
        int argument,
        int word,
        bool isStrict,
        in CommandCompletionContext context,
        List<CommandFormFit> fits)
    {
        int count = form.Arguments.Count;
        if (word == words.Count)
        {
            // What may be left out lets the next one be typed in its place.
            for (int next = argument; ; next++)
            {
                AddFit(fits, new CommandFormFit(form, next < count ? next : -1, isStrict));
                if (next >= count || !form.Arguments[next].IsOptional)
                {
                    return;
                }
            }
        }

        if (argument >= count)
        {
            return;
        }

        CommandArgument current = form.Arguments[argument];
        if (current.IsOptional)
        {
            Walk(form, words, argument + 1, word, isStrict, in context, fits);
        }

        if (current.Kind == CommandArgumentKind.Text)
        {
            AddFit(fits, new CommandFormFit(form, argument, isStrict));
            return;
        }

        bool isWord = IsOneOf(current, words[word]);
        if (current.IsKeyword && !isWord)
        {
            return;
        }

        bool isKnown = isWord ||
            (current.Kind != CommandArgumentKind.None && CommandValueSources.For(current.Kind, in context).Knows(words[word]));
        Walk(form, words, argument + 1, word + 1, isStrict && isKnown, in context, fits);
    }

    private static void AddFit(List<CommandFormFit> fits, CommandFormFit fit)
    {
        if (!fits.Contains(fit))
        {
            fits.Add(fit);
        }
    }

    private static bool IsOneOf(CommandArgument argument, string typed)
    {
        for (int i = 0; i < argument.Words.Count; i++)
        {
            if (string.Equals(argument.Words[i], typed, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
