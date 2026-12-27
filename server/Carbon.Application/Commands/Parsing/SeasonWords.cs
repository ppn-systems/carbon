// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Common.Seasons;
using Carbon.Economy.Seasons;

namespace Carbon.Application.Commands.Parsing;

/// <summary>The words of a season switch: the seasons, <c>off</c> and <c>auto</c>.</summary>
internal static class SeasonWords
{
    private const string Off = "off";
    private const string Auto = "auto";

    public static IReadOnlyList<string> Offered { get; } = Build();

    public static bool TryRead(string word, out SeasonSwitch request)
    {
        request = default;
        if (string.Equals(word, Auto, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!SeasonCodes.TryParse(string.Equals(word, Off, StringComparison.OrdinalIgnoreCase) ? SeasonCodes.Of(SeasonKind.None) : word, out SeasonKind season))
        {
            return false;
        }

        request = new SeasonSwitch(season);
        return true;
    }

    private static string[] Build()
    {
        List<string> words = [];
        foreach (SeasonKind season in Enum.GetValues<SeasonKind>())
        {
            if (season != SeasonKind.None)
            {
                words.Add(SeasonCodes.Of(season));
            }
        }

        words.Add(Off);
        words.Add(Auto);
        return [.. words];
    }
}
