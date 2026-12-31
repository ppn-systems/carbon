// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Hud.Chat.Autocomplete.Sources;

/// <summary>The values of one kind of argument (ADR-132).</summary>
internal interface ICommandValueSource
{
    /// <summary>Gets whether <paramref name="word"/> is a value of this kind.</summary>
    bool Knows(string word);

    /// <summary>Adds the values that start with <paramref name="prefix"/>.</summary>
    void Offer(string prefix, List<CommandSuggestion> output);
}
