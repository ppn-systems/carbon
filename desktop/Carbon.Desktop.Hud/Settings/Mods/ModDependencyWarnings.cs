// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;

namespace Carbon.Desktop.Hud.Settings.Mods;

/// <summary>Says for each pack of a choice which dependencies it lacks.</summary>
internal static class ModDependencyWarnings
{
    /// <summary>
    /// Judges <paramref name="packs"/>: a chosen pack needs the other chosen ones or <paramref name="serverMods"/>, and
    /// one not chosen also counts the chosen ones that lack nothing.
    /// </summary>
    public static void Judge(IReadOnlyList<ModChoiceEntry> packs, IReadOnlyList<ServerModSummary> serverMods)
    {
        HashSet<string> there = new(StringComparer.Ordinal);
        for (int i = 0; i < serverMods.Count; i++)
        {
            _ = there.Add(serverMods[i].Id);
        }

        Judge(packs, enabled: true, there);
        for (int i = 0; i < packs.Count; i++)
        {
            if (packs[i] is { IsEnabled: true, MissingDependencies.Count: 0 } chosen)
            {
                _ = there.Add(chosen.Id);
            }
        }

        Judge(packs, enabled: false, there);
    }

    private static void Judge(IReadOnlyList<ModChoiceEntry> packs, bool enabled, HashSet<string> there)
    {
        Dictionary<string, ModChoiceEntry> judged = new(StringComparer.Ordinal);
        List<ModNeed> needs = [];
        for (int i = 0; i < packs.Count; i++)
        {
            if (packs[i].IsEnabled == enabled)
            {
                packs[i].MissingDependencies = [];
                judged[packs[i].Id] = packs[i];
                needs.Add(new ModNeed(packs[i].Id, packs[i].Found.Manifest.Dependencies));
            }
        }

        foreach (ModLack lack in ModDependencies.FindLacking(needs, there))
        {
            judged[lack.Id].MissingDependencies = lack.Missing;
        }
    }
}
