// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Hud.Chat.Autocomplete.Sources;

/// <summary>Values that are a list: players, selectors, codes of a catalog.</summary>
internal sealed class WordListSource : ICommandValueSource
{
    private readonly IReadOnlyList<string> _words;

    public WordListSource(IReadOnlyList<string> words) => _words = words ?? [];

    public bool Knows(string word)
    {
        for (int i = 0; i < _words.Count; i++)
        {
            if (string.Equals(_words[i], word, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public void Offer(string prefix, List<CommandSuggestion> output)
    {
        for (int i = 0; i < _words.Count; i++)
        {
            string word = _words[i];
            if (word.Length > 0 && word.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                Add(output, word);
            }
        }
    }

    /// <summary>Adds <paramref name="token"/> unless it is listed already.</summary>
    public static void Add(List<CommandSuggestion> output, string token)
    {
        for (int i = 0; i < output.Count; i++)
        {
            if (string.Equals(output[i].Token, token, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        output.Add(new CommandSuggestion(token, token, string.Empty));
    }
}
