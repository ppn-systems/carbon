// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.InMemory;

/// <summary>In-memory <see cref="IBountyStore"/> (tests and stores without a database).</summary>
public sealed class InMemoryBountyStore : IBountyStore
{
    private readonly Dictionary<(Guid CharacterId, int DayNumber, byte SlotIndex), BountyProgressRecord> _rows = new();
    private readonly Lock _gate = new();

    /// <inheritdoc/>
    public Task<IReadOnlyList<BountyProgressRecord>> LoadByCharacterDayAsync(
        Guid characterId,
        int dayNumber,
        CancellationToken ct = default)
    {
        lock (_gate)
        {
            List<BountyProgressRecord> result = [];
            foreach (((Guid cId, int day, byte _), BountyProgressRecord row) in _rows)
            {
                if (cId == characterId && day == dayNumber)
                {
                    result.Add(row);
                }
            }

            result.Sort(static (a, b) => a.SlotIndex.CompareTo(b.SlotIndex));
            return Task.FromResult<IReadOnlyList<BountyProgressRecord>>(result);
        }
    }

    /// <inheritdoc/>
    public Task UpsertAsync(BountyProgressRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        lock (_gate)
        {
            _rows[(record.CharacterId, record.DayNumber, record.SlotIndex)] = record;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteBeforeDayAsync(int minDayNumber, CancellationToken ct = default)
    {
        lock (_gate)
        {
            List<(Guid, int, byte)> toRemove = [];
            foreach ((Guid, int, byte) key in _rows.Keys)
            {
                if (key.Item2 < minDayNumber)
                {
                    toRemove.Add(key);
                }
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                _ = _rows.Remove(toRemove[i]);
            }
        }

        return Task.CompletedTask;
    }
}
