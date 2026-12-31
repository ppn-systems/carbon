// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social.Commands;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Chat.Autocomplete.Sources;
using Carbon.Desktop.Hud.Chat.Messages;

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>
/// What can be offered for a line being typed: the verbs, or the values of the argument being typed in the forms that
/// still fit (ADR-132). It knows no command of the server.
/// </summary>
internal static class CommandCompletion
{
    /// <summary>Fills <paramref name="output"/> with completions and <paramref name="hint"/> with the line above the field.</summary>
    public static void Populate(
        string input,
        IReadOnlyList<CommandTreeEntry> serverCommands,
        in CommandCompletionContext context,
        List<CommandSuggestion> output,
        List<CommandHintPart> hint)
    {
        ArgumentNullException.ThrowIfNull(serverCommands);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(hint);
        output.Clear();
        hint.Clear();
        if (string.IsNullOrEmpty(input) || input[0] != '/')
        {
            return;
        }

        List<string> words = [.. input[1..].Split(' ', StringSplitOptions.RemoveEmptyEntries)];
        string prefix = string.Empty;
        if (words.Count > 0 && input[^1] != ' ')
        {
            prefix = words[^1];
            words.RemoveAt(words.Count - 1);
        }

        if (words.Count == 0)
        {
            PopulateVerbs(prefix, serverCommands, output);
            return;
        }

        string typed = words[0];
        words.RemoveAt(0);
        if (FindServerCommand(typed, serverCommands) is { } entry)
        {
            if (entry.Shape is { } shape)
            {
                PopulateArguments(entry.Name, shape, words, prefix, in context, output, hint);
            }
            else if (entry.Note.Length > 0)
            {
                hint.Add(new CommandHintPart(entry.Note, IsAccent: false));
            }
        }
        else if (LocalChatCommandCatalog.TryFind(typed, out LocalChatCommandDefinition local))
        {
            PopulateArguments(local.Verb, local.Shape, words, prefix, in context, output, hint);
            if (local.AboutKey is { } about && hint.Count > 0)
            {
                hint.Add(new CommandHintPart(" — " + GameText.Get(about), IsAccent: false));
            }
        }
    }

    /// <summary>
    /// Gets the line with <paramref name="suggestion"/> in place of the whole word the caret is in, and the caret after
    /// that word and its space. The rest of the line stays.
    /// </summary>
    public static (string Line, int Caret) Apply(string line, int caret, in CommandSuggestion suggestion)
    {
        int start = ChatWords.Start(line, caret);
        ReadOnlySpan<char> rest = line.AsSpan(ChatWords.End(line, caret));
        string word = start == 0 ? "/" + suggestion.Token : suggestion.Token;
        string completed = string.Concat(line.AsSpan(0, start), word, rest.IsEmpty ? " " : rest);
        return (completed, start + word.Length + 1);
    }

    private static CommandTreeEntry? FindServerCommand(string typed, IReadOnlyList<CommandTreeEntry> serverCommands)
    {
        for (int i = 0; i < serverCommands.Count; i++)
        {
            CommandTreeEntry entry = serverCommands[i];
            if (string.Equals(typed, entry.Name, StringComparison.OrdinalIgnoreCase) ||
                Array.Exists(entry.Aliases, alias => string.Equals(typed, alias, StringComparison.OrdinalIgnoreCase)))
            {
                return entry;
            }
        }

        return null;
    }

    private static void PopulateVerbs(string prefix, IReadOnlyList<CommandTreeEntry> serverCommands, List<CommandSuggestion> output)
    {
        for (int i = 0; i < serverCommands.Count; i++)
        {
            CommandTreeEntry entry = serverCommands[i];
            string hint = entry.Shape is { } shape ? CommandHintWriter.Arguments(shape) : entry.Note;
            AddVerb(output, prefix, entry.Name, hint);
            for (int a = 0; a < entry.Aliases.Length; a++)
            {
                AddVerb(output, prefix, entry.Aliases[a], hint);
            }
        }

        foreach (LocalChatCommandDefinition local in LocalChatCommandCatalog.All)
        {
            AddVerb(output, prefix, local.Verb, Described(local));
        }

        output.Sort(static (a, b) => string.Compare(a.Token, b.Token, StringComparison.OrdinalIgnoreCase));
    }

    private static string Described(LocalChatCommandDefinition local)
    {
        string arguments = CommandHintWriter.Arguments(local.Shape);
        if (local.AboutKey is not { } about)
        {
            return arguments;
        }

        return arguments.Length > 0 ? arguments + " — " + GameText.Get(about) : "— " + GameText.Get(about);
    }

    private static void AddVerb(List<CommandSuggestion> output, string prefix, string verb, string hint)
    {
        if (verb.Length == 0 || !verb.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        for (int i = 0; i < output.Count; i++)
        {
            if (string.Equals(output[i].Token, verb, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        output.Add(new CommandSuggestion(verb, "/" + verb, hint));
    }

    private static void PopulateArguments(
        string verb,
        CommandShape shape,
        List<string> words,
        string prefix,
        in CommandCompletionContext context,
        List<CommandSuggestion> output,
        List<CommandHintPart> hint)
    {
        List<CommandFormFit> fits = CommandFormMatcher.Match(shape, words, in context);
        foreach (CommandForm form in shape.Forms)
        {
            bool survives = false;
            int current = -1;
            bool offeredHere = false;
            foreach (CommandFormFit fit in fits)
            {
                if (!ReferenceEquals(fit.Form, form))
                {
                    continue;
                }

                survives = true;
                if (fit.Next < 0)
                {
                    continue;
                }

                int before = output.Count;
                bool offers = Offer(form.Arguments[fit.Next], prefix, in context, output) || output.Count > before;
                // The accent is on the argument the word can be for: the first that offers it.
                if (current < 0 || (offers && !offeredHere))
                {
                    current = fit.Next;
                    offeredHere = offers;
                }
            }

            if (survives)
            {
                CommandHintWriter.Append(hint, verb, form, current);
            }
        }
    }

    // Gets whether a value of the argument starts with the prefix, listed already or not.
    private static bool Offer(
        CommandArgument argument,
        string prefix,
        in CommandCompletionContext context,
        List<CommandSuggestion> output)
    {
        List<CommandSuggestion> values = [];
        new WordListSource(argument.Words).Offer(prefix, values);
        CommandValueSources.For(argument.Kind, in context).Offer(prefix, values);
        foreach (CommandSuggestion value in values)
        {
            WordListSource.Add(output, value.Token);
        }

        return values.Count > 0;
    }
}
