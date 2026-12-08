// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Pure topological sorter validating mod dependency existence/cycles and ordering packs deterministically by
/// dependency order, <see cref="ModManifest.LoadOrder"/>, and <see cref="ModManifest.Id"/> (ADR-069).
/// </summary>
public static class ModDependencySorter
{
    /// <summary>Validates dependencies and returns <paramref name="candidates"/> in deterministic load order.</summary>
    public static ModPackEntry[] Sort(ReadOnlySpan<ModPackEntry> candidates)
    {
        if (candidates.IsEmpty)
        {
            return [];
        }

        Dictionary<string, ModPackEntry> byId = new(candidates.Length, StringComparer.Ordinal);
        List<ModPackEntry> ordered = new(candidates.Length);
        for (int i = 0; i < candidates.Length; i++)
        {
            ModPackEntry entry = candidates[i];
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

        ordered.Sort(static (a, b) =>
        {
            int cmp = a.Manifest.LoadOrder.CompareTo(b.Manifest.LoadOrder);
            return cmp != 0 ? cmp : string.Compare(a.Manifest.Id, b.Manifest.Id, StringComparison.Ordinal);
        });

        List<ModPackEntry> sorted = new(ordered.Count);
        Dictionary<string, int> state = new(ordered.Count, StringComparer.Ordinal); // 1 = visiting, 2 = visited
        for (int i = 0; i < ordered.Count; i++)
        {
            Visit(ordered[i].Manifest.Id, byId, state, sorted);
        }

        return [.. sorted];
    }

    private static void Visit(
        string id,
        Dictionary<string, ModPackEntry> byId,
        Dictionary<string, int> state,
        List<ModPackEntry> sorted)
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
        ModPackEntry entry = byId[id];
        string[] deps = entry.Manifest.Dependencies;
        for (int i = 0; i < deps.Length; i++)
        {
            Visit(deps[i], byId, state, sorted);
        }

        state[id] = 2;
        sorted.Add(entry);
    }
}
