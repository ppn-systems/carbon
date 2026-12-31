// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Configuration.Ini;

namespace Carbon.Desktop.Abstractions.Configuration.Profiles;

/// <summary>A file of the player's that holds a list, one section an entry.</summary>
internal static class IniEntries
{
    /// <summary>The first line of every section under <paramref name="prefix"/> that <paramref name="isUnusable"/> names.</summary>
    public static IEnumerable<int> UnusableLines(IniDocument document, string prefix, Func<IniDocument, string, bool> isUnusable)
    {
        foreach (string section in document.Sections)
        {
            if (section.StartsWith(prefix, StringComparison.Ordinal) && isUnusable(document, section))
            {
                foreach (IniEntry entry in document.InSection(section))
                {
                    yield return entry.Line;
                    break;
                }
            }
        }
    }

    /// <summary><paramref name="name"/>, or it with the first number from 2 that makes it new; takes the answer.</summary>
    public static string TakeSectionName(string name, HashSet<string> taken)
    {
        string candidate = name;
        for (int suffix = 2; !taken.Add(candidate); suffix++)
        {
            candidate = string.Create(CultureInfo.InvariantCulture, $"{name}_{suffix}");
        }

        return candidate;
    }
}
