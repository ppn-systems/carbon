// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Reads disabled mod IDs from the optional <c>mods.json</c> toggle file (ADR-069).
/// </summary>
internal static class ModToggleReader
{
    public static FrozenSet<string> ReadDisabledIds(string modsDirectory)
    {
        ModToggleDocument doc = ModToggleStore.Read(modsDirectory);
        if (doc.DisabledMods.Count == 0)
        {
            return FrozenSet<string>.Empty;
        }

        HashSet<string> disabled = new(doc.DisabledMods, StringComparer.Ordinal);
        return disabled.Count == 0 ? FrozenSet<string>.Empty : disabled.ToFrozenSet(StringComparer.Ordinal);
    }
}
