// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Configuration.Modding;

/// <summary>Which packs lack a dependency (ADR-069). A pack that lacks one satisfies nobody.</summary>
public static class ModDependencies
{
    /// <summary>
    /// Takes the packs that lack a dependency out of <paramref name="packs"/>, until nothing more drops out, and returns
    /// them in the order they dropped. An id is there when a pack left in <paramref name="packs"/> or
    /// <paramref name="alsoThere"/> has it. A pack in a cycle whose members are all there lacks nothing.
    /// </summary>
    public static ModLack[] FindLacking(IReadOnlyList<ModNeed> packs, IReadOnlyCollection<string>? alsoThere = null)
    {
        ArgumentNullException.ThrowIfNull(packs);
        List<ModNeed> left = [.. packs];
        List<(ModNeed Pack, string Cause)> dropped = [];
        HashSet<string> there = new(StringComparer.Ordinal);
        for (bool removed = true; removed;)
        {
            removed = false;
            Gather(there, left, alsoThere);
            for (int i = left.Count - 1; i >= 0; i--)
            {
                if (Missing(left[i], there) is [string cause, ..])
                {
                    dropped.Add((left[i], cause));
                    left.RemoveAt(i);
                    removed = true;
                }
            }
        }

        Gather(there, left, alsoThere);
        List<ModLack> lacking = new(dropped.Count);
        foreach ((ModNeed pack, string cause) in dropped)
        {
            lacking.Add(new ModLack(pack.Id, cause, Missing(pack, there)));
        }

        return [.. lacking];
    }

    private static List<string> Missing(ModNeed pack, HashSet<string> there)
    {
        List<string> missing = [];
        for (int i = 0; i < pack.Dependencies.Count; i++)
        {
            if (!there.Contains(pack.Dependencies[i]))
            {
                missing.Add(pack.Dependencies[i]);
            }
        }

        return missing;
    }

    private static void Gather(HashSet<string> there, List<ModNeed> packs, IReadOnlyCollection<string>? alsoThere)
    {
        there.Clear();
        if (alsoThere is not null)
        {
            there.UnionWith(alsoThere);
        }

        for (int i = 0; i < packs.Count; i++)
        {
            _ = there.Add(packs[i].Id);
        }
    }
}
