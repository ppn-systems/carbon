// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Hud.Chat.Autocomplete.Sources;

/// <summary>A kind whose values come from several sources, offered in their order.</summary>
internal sealed class CompositeSource : ICommandValueSource
{
    private readonly ICommandValueSource[] _sources;

    public CompositeSource(params ICommandValueSource[] sources) => _sources = sources;

    public bool Knows(string word)
    {
        foreach (ICommandValueSource source in _sources)
        {
            if (source.Knows(word))
            {
                return true;
            }
        }

        return false;
    }

    public void Offer(string prefix, List<CommandSuggestion> output)
    {
        foreach (ICommandValueSource source in _sources)
        {
            source.Offer(prefix, output);
        }
    }
}
