// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;

namespace Carbon.Desktop.Hud.Chat.Autocomplete.Sources;

/// <summary>A coordinate: a number, or one relative to the player, of which <c>~</c> is offered.</summary>
internal sealed class CoordinateSource : ICommandValueSource
{
    private const string Here = "~";

    public bool Knows(string word) =>
        word.StartsWith('~') || float.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out _);

    public void Offer(string prefix, List<CommandSuggestion> output)
    {
        if (prefix.Length == 0 || prefix[0] == '~')
        {
            WordListSource.Add(output, Here);
        }
    }
}
