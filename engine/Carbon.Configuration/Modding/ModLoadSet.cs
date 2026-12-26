// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Which of the packs that are on can load together on a client: those it can read, whose dependencies can all load before
/// them. The others are written down with the reason.
/// </summary>
internal static class ModLoadSet
{
    /// <summary>Returns the packs of <paramref name="enabled"/> that load.</summary>
    /// <param name="enabled">The packs that are on.</param>
    /// <param name="check">Throws for a pack whose contents the client cannot read.</param>
    /// <param name="leftOut">Where the others are written down.</param>
    public static List<ModPack> Of(List<ModPack> enabled, Action<ModPack>? check, ICollection<ModLeftOut> leftOut) =>
        KeepSatisfied(PassingCheck(enabled, check, leftOut), leftOut);

    // The packs of `enabled` that `check` accepts; the rest stay listed but do not load.
    private static List<ModPack> PassingCheck(List<ModPack> enabled, Action<ModPack>? check, ICollection<ModLeftOut> leftOut)
    {
        if (check is null)
        {
            return enabled;
        }

        List<ModPack> passing = new(enabled.Count);
        for (int i = 0; i < enabled.Count; i++)
        {
            try
            {
                check(enabled[i]);
                passing.Add(enabled[i]);
            }
            catch (Exception ex) when (ModScanFault.IsBadFile(ex))
            {
                leftOut.Add(new ModLeftOut(enabled[i].Manifest.Id, ModLeftOutReason.Broken));
            }
        }

        return passing;
    }

    // The packs of `enabled` whose dependencies can all load before them.
    private static List<ModPack> KeepSatisfied(List<ModPack> enabled, ICollection<ModLeftOut> leftOut)
    {
        List<ModPack> remaining = [.. enabled];
        foreach (ModLack lack in ModDependencies.FindLacking(remaining.ConvertAll(pack => new ModNeed(pack.Manifest.Id, pack.Manifest.Dependencies))))
        {
            leftOut.Add(new ModLeftOut(lack.Id, ModLeftOutReason.MissingDependency, lack.Cause));
            _ = remaining.RemoveAll(pack => string.Equals(pack.Manifest.Id, lack.Id, StringComparison.Ordinal));
        }

        // Every dependency is present now, so whatever can never be placed is in a cycle or behind one.
        List<ModPack> satisfied = new(remaining.Count);
        HashSet<string> placed = new(StringComparer.Ordinal);
        for (bool added = true; added;)
        {
            added = false;
            for (int i = remaining.Count - 1; i >= 0; i--)
            {
                ModManifest manifest = remaining[i].Manifest;
                if (Array.TrueForAll(manifest.Dependencies, placed.Contains))
                {
                    _ = placed.Add(manifest.Id);
                    satisfied.Add(remaining[i]);
                    remaining.RemoveAt(i);
                    added = true;
                }
            }
        }

        for (int i = 0; i < remaining.Count; i++)
        {
            ModManifest manifest = remaining[i].Manifest;
            string dependency = Array.Find(manifest.Dependencies, dep => !placed.Contains(dep)) ?? manifest.Id;
            leftOut.Add(new ModLeftOut(manifest.Id, ModLeftOutReason.DependencyCycle, dependency));
        }

        return satisfied;
    }
}
