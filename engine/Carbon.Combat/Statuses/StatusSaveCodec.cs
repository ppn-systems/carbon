// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Carbon.Combat.Statuses.Config;

namespace Carbon.Combat.Statuses;

/// <summary>
/// The saved text of status effects (ADR-073), written and read here: a leading <c>v1</c> token, then
/// <c>key:remainingMs:stacks:level</c> entries, all joined by <c>;</c>. Only effects marked <c>persist</c> are written.
/// Cold path (saves and world entry).
/// </summary>
/// <param name="catalog">The definitions in effect, asked on every call, so a reload is followed.</param>
/// <param name="tickRate">Simulation ticks per second.</param>
public sealed class StatusSaveCodec(Func<StatusEffectCatalog> catalog, ushort tickRate)
{
    /// <summary>Leading token of the format with levels (ADR-036 D5).</summary>
    private const string FormatV1 = "v1";

    /// <summary>Writes the persisted ones of <paramref name="active"/>; empty when there is none.</summary>
    public string Write(ReadOnlySpan<ActiveStatusEffect> active)
    {
        if (active.IsEmpty)
        {
            return string.Empty;
        }

        StatusEffectCatalog definitions = catalog();
        StringBuilder text = new();
        for (int i = 0; i < active.Length; i++)
        {
            if (!definitions.TryGet(active[i].EffectId, out StatusEffectDefinition definition) || !definition.Persist)
            {
                continue;
            }

            _ = text.Append(text.Length == 0 ? FormatV1 : string.Empty)
                .Append(';')
                .Append(definition.Key)
                .Append(':')
                .Append(active[i].Time.RemainingMs(tickRate).ToString(CultureInfo.InvariantCulture))
                .Append(':')
                .Append(active[i].Stacks.ToString(CultureInfo.InvariantCulture))
                .Append(':')
                .Append(active[i].Values.Level.ToString(CultureInfo.InvariantCulture));
        }

        return text.ToString();
    }

    /// <summary>
    /// Reads the entries of <paramref name="text"/>. Unknown keys, derived effects and malformed entries are skipped.
    /// With <paramref name="persistedOnly"/> the text must start with <c>v1</c> and name persisted effects; without it
    /// (the screenshot debug override) unprefixed <c>key:remainingMs:stacks</c> entries at level 1 are read too.
    /// </summary>
    public List<SavedStatus> Read(string? text, bool persistedOnly)
    {
        string[] items = (text ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        bool versioned = items.Length > 0 && string.Equals(items[0], FormatV1, StringComparison.Ordinal);
        List<SavedStatus> saved = [];
        if (persistedOnly && !versioned)
        {
            return saved;
        }

        StatusEffectCatalog definitions = catalog();
        for (int index = versioned ? 1 : 0; index < items.Length; index++)
        {
            string[] parts = items[index].Split(':');
            byte level = 1;
            if (parts.Length != (versioned ? 4 : 3) ||
                (versioned && (!byte.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out level) || level == 0)) ||
                !definitions.TryGetByKey(parts[0], out StatusEffectDefinition definition) ||
                (persistedOnly && !definition.Persist) ||
                definition.Derived != StatusDerivation.None ||
                !uint.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out uint remainingMs) ||
                !byte.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out byte stacks) ||
                remainingMs == 0U)
            {
                continue;
            }

            saved.Add(new SavedStatus(definition, remainingMs, stacks, level));
        }

        return saved;
    }
}
