// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Pure topological sorter validating mod dependency existence/cycles and ordering packs deterministically by
/// dependency order, optional <c>mods.json</c> priority overrides, <see cref="ModManifest.LoadOrder"/>, and
/// <see cref="ModManifest.Id"/> (ADR-069, ADR-071).
/// </summary>
public static class ModDependencySorter
{
    /// <summary>Validates dependencies and returns <paramref name="candidates"/> in deterministic load order.</summary>
    public static ModPack[] Sort(ReadOnlySpan<ModPack> candidates, IReadOnlyDictionary<string, int>? priorityOverrides = null)
    {
        if (candidates.IsEmpty)
        {
            return [];
        }

        Dictionary<string, ModPack> byId = new(candidates.Length, StringComparer.Ordinal);
        List<ModPack> ordered = new(candidates.Length);
        for (int i = 0; i < candidates.Length; i++)
        {
            ModPack entry = candidates[i];
            if (!byId.TryAdd(entry.Manifest.Id, entry))
            {
                throw new InvalidDataException($"Duplicate mod id '{entry.Manifest.Id}' provided for sorting.");
            }

            ordered.Add(entry);
        }

        for (int i = 0; i < ordered.Count; i++)
        {
            ModManifest manifest = ordered[i].Manifest;
            for (int d = 0; d < manifest.Dependencies.Length; d++)
            {
                string depId = manifest.Dependencies[d];
                if (!byId.ContainsKey(depId))
                {
                    throw new InvalidDataException($"Mod '{manifest.Id}' requires dependency '{depId}' which is missing or disabled.");
                }
            }
        }

        ordered.Sort((a, b) => CompareByPriority(a, b, priorityOverrides));

        List<ModPack> sorted = new(ordered.Count);
        Dictionary<string, int> state = new(ordered.Count, StringComparer.Ordinal); // 1 = visiting, 2 = visited
        for (int i = 0; i < ordered.Count; i++)
        {
            Visit(ordered[i].Manifest.Id, byId, state, sorted);
        }

        return [.. sorted];
    }

    internal static int CompareByPriority(ModPack a, ModPack b, IReadOnlyDictionary<string, int>? priorityOverrides)
    {
        if (priorityOverrides is { Count: > 0 })
        {
            bool aHas = priorityOverrides.TryGetValue(a.Manifest.Id, out int aPos);
            bool bHas = priorityOverrides.TryGetValue(b.Manifest.Id, out int bPos);
            if (aHas && bHas)
            {
                int cmp = aPos.CompareTo(bPos);
                if (cmp != 0)
                {
                    return cmp;
                }
            }
            else if (aHas != bHas)
            {
                // Explicit entries from mods.json sort deterministically ahead of/relative to unlisted defaults.
                return aHas ? -1 : 1;
            }
        }

        int orderCmp = a.Manifest.LoadOrder.CompareTo(b.Manifest.LoadOrder);
        return orderCmp != 0 ? orderCmp : string.Compare(a.Manifest.Id, b.Manifest.Id, StringComparison.Ordinal);
    }

    private static void Visit(
        string id,
        Dictionary<string, ModPack> byId,
        Dictionary<string, int> state,
        List<ModPack> sorted)
    {
        if (state.TryGetValue(id, out int s))
        {
            if (s == 1)
            {
                throw new InvalidDataException($"Circular mod dependency detected involving '{id}'.");
            }

            return;
        }

        state[id] = 1;
        ModPack entry = byId[id];
        string[] deps = entry.Manifest.Dependencies;
        for (int i = 0; i < deps.Length; i++)
        {
            Visit(deps[i], byId, state, sorted);
        }

        state[id] = 2;
        sorted.Add(entry);
    }
}
