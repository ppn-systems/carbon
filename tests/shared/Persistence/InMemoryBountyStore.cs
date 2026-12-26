// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Economy.Bounties;

namespace Carbon.Testing.Persistence;

/// <summary>In-memory <see cref="IBountyStore"/> of the tests.</summary>
public sealed class InMemoryBountyStore : IBountyStore
{
    private readonly Dictionary<(Guid CharacterId, int DayNumber, byte SlotIndex), BountyProgressRecord> _rows = new();
    private readonly Lock _gate = new();

    /// <summary>Gets or sets whether every write of progress fails, as with a database that is down.</summary>
    public bool Down { get; set; }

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
                if (row.CharacterId == characterId && BountySlotStates.Holds(row.State) && !(row.DayNumber <= held))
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
        if (this.Down)
        {
            return Task.FromException(new IOException("the store is down"));
        }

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
                if (BountySlotStates.Holds(row.State))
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
}
