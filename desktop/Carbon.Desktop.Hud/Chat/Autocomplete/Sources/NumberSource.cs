// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;

namespace Carbon.Desktop.Hud.Chat.Autocomplete.Sources;

/// <summary>A number: recognised, never offered.</summary>
internal sealed class NumberSource : ICommandValueSource
{
    public bool Knows(string word) => float.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out _);

    public void Offer(string prefix, List<CommandSuggestion> output)
    {
    }
}
