// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items;

namespace Carbon.Infrastructure.Persistence.InMemory;

/// <summary>In-memory <see cref="IBountyStore"/> (tests and stores without a database).</summary>
public sealed class InMemoryBountyStore : IBountyStore
{
    private readonly Dictionary<(Guid CharacterId, int DayNumber, byte SlotIndex), BountyProgressRecord> _rows = new();
    private readonly Lock _gate = new();

    /// <inheritdoc/>
    public Task<IReadOnlyList<BountyProgressRecord>> LoadBoardAsync(
        Guid characterId,
        int today,
        CancellationToken ct = default)
    {
        lock (_gate)
        {
            int? held = null;
            foreach (BountyProgressRecord row in _rows.Values)
            {
                if (row.CharacterId == characterId && IsContract(row) && !(row.DayNumber <= held))
                {
                    held = row.DayNumber;
                }
            }

            List<BountyProgressRecord> result = [];
            foreach (BountyProgressRecord row in _rows.Values)
            {
                if (row.CharacterId == characterId && row.DayNumber == (held ?? today))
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
            HashSet<(Guid, int)> held = [];
            foreach (BountyProgressRecord row in _rows.Values)
            {
                if (IsContract(row))
                {
                    _ = held.Add((row.CharacterId, row.DayNumber));
                }
            }

            List<(Guid, int, byte)> toRemove = [];
            foreach ((Guid CharacterId, int DayNumber, byte SlotIndex) key in _rows.Keys)
            {
                if (key.DayNumber < minDayNumber && !held.Contains((key.CharacterId, key.DayNumber)))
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

    private static bool IsContract(BountyProgressRecord row) => row.State is BountySlotState.Accepted or BountySlotState.Completed;
}
