// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.World;

namespace Carbon.Host.Networking;

/// <summary>
/// Reuses the structure-of-arrays columns of <c>StatusEffectSync</c> between sends (audit ALLOC-6).
/// The packet serializes each array by its <see cref="Array.Length"/>, so columns are pooled per exact entry count
/// and returned once the async send completes.
/// </summary>
internal sealed class StatusEffectColumnPool
{
    /// <summary>Snapshots with more entries than this are not pooled.</summary>
    internal const int MaxPooledCount = 32;

    /// <summary>Column sets kept per entry count.</summary>
    internal const int MaxSetsPerCount = 64;

    private readonly Stack<StatusEffectColumns>?[] _byCount = new Stack<StatusEffectColumns>?[MaxPooledCount + 1];
    private readonly Lock _gate = new();

    /// <summary>Rents columns of exactly <paramref name="entries"/>.Length and copies the entries into them.</summary>
    public StatusEffectColumns Rent(ReadOnlySpan<StatusEffectEntry> entries)
    {
        int count = entries.Length;
        if (count == 0)
        {
            return StatusEffectColumns.Empty;
        }

        StatusEffectColumns? columns = null;
        if (count <= MaxPooledCount)
        {
            lock (_gate)
            {
                Stack<StatusEffectColumns>? stack = _byCount[count];
                if (stack is not null && stack.Count > 0)
                {
                    columns = stack.Pop();
                }
            }
        }

        columns ??= new StatusEffectColumns(count);
        columns.CopyFrom(entries);
        return columns;
    }

    /// <summary>Returns columns rented from <see cref="Rent"/>. The caller must no longer reference their arrays.</summary>
    public void Return(StatusEffectColumns columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        int count = columns.Count;
        if (count == 0 || count > MaxPooledCount)
        {
            return;
        }

        lock (_gate)
        {
            Stack<StatusEffectColumns> stack = _byCount[count] ??= new Stack<StatusEffectColumns>();
            if (stack.Count < MaxSetsPerCount)
            {
                stack.Push(columns);
            }
        }
    }
}
