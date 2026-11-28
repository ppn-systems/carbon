// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.World;

namespace Carbon.Host.Networking;

/// <summary>
/// Reuses the structure-of-arrays columns of <c>EntityDeltaBatch</c> between sends (audit round 2, PERF-3).
/// The packet serializes each array by its <see cref="Array.Length"/>, so the columns must be exactly as long as the
/// batch. They are therefore pooled per entry count rather than rented from <c>ArrayPool</c>, which would hand out
/// longer arrays and put garbage on the wire. A stable AoI sends the same few counts every tick, so after warm-up a
/// delta batch allocates no columns.
/// </summary>
/// <remarks>Thread-safe: columns are rented on the tick thread and returned when the async send completes.</remarks>
internal sealed class DeltaColumnPool
{
    /// <summary>Batches with more entries than this are not pooled (they allocate, as before).</summary>
    internal const int MaxPooledCount = 512;

    /// <summary>Column sets kept per entry count (bounded so a burst cannot pin memory).</summary>
    internal const int MaxSetsPerCount = 64;

    private readonly Stack<DeltaColumns>?[] _byCount = new Stack<DeltaColumns>?[MaxPooledCount + 1];
    private readonly Lock _gate = new();

    /// <summary>Rents columns of exactly <paramref name="entries"/>.Length and copies the entries into them.</summary>
    public DeltaColumns Rent(ReadOnlySpan<EntityDeltaEntry> entries)
    {
        int count = entries.Length;
        DeltaColumns? columns = null;
        if (count == 0)
        {
            return DeltaColumns.Empty;
        }

        if (count <= MaxPooledCount)
        {
            lock (_gate)
            {
                Stack<DeltaColumns>? stack = _byCount[count];
                if (stack is not null && stack.Count > 0)
                {
                    columns = stack.Pop();
                }
            }
        }

        columns ??= new DeltaColumns(count);
        columns.CopyFrom(entries);
        return columns;
    }

    /// <summary>Returns columns rented from <see cref="Rent"/>. The caller must no longer reference their arrays.</summary>
    public void Return(DeltaColumns columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        int count = columns.Count;
        if (count == 0 || count > MaxPooledCount)
        {
            return;
        }

        lock (_gate)
        {
            Stack<DeltaColumns> stack = _byCount[count] ??= new Stack<DeltaColumns>();
            if (stack.Count < MaxSetsPerCount)
            {
                stack.Push(columns);
            }
        }
    }
}
