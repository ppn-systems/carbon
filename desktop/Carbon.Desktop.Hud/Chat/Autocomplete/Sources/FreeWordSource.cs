// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Hud.Chat.Autocomplete.Sources;

/// <summary>A word the client cannot list, such as an account name.</summary>
internal sealed class FreeWordSource : ICommandValueSource
{
    public bool Knows(string word) => true;

    public void Offer(string prefix, List<CommandSuggestion> output)
    {
    }
}
