// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.InMemory;

/// <summary>In-memory <see cref="ITowerStore"/> (tests and stores without a database).</summary>
public sealed class InMemoryTowerStore : ITowerStore
{
    private readonly Dictionary<Guid, TowerProgressRecord> _rows = new();
    private readonly Lock _gate = new();

    /// <inheritdoc/>
    public Task<TowerProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_rows.GetValueOrDefault(characterId));
        }
    }

    /// <inheritdoc/>
    public Task SaveHighestFloorAsync(Guid characterId, int floor, CancellationToken ct = default)
    {
        lock (_gate)
        {
            TowerProgressRecord row = _rows.GetValueOrDefault(characterId);
            _rows[characterId] = row with { HighestFloor = Math.Max(row.HighestFloor, floor) };
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<bool> TryClaimAsync(Guid characterId, int week, int milestoneBit, CancellationToken ct = default)
    {
        lock (_gate)
        {
            TowerProgressRecord row = _rows.GetValueOrDefault(characterId);
            int claimed = row.ClaimedIn(week);
            // The week only moves forward: a claim read before Monday must not overwrite one made after it.
            if (week < row.Week || (claimed & milestoneBit) != 0)
            {
                return Task.FromResult(false);
            }

            _rows[characterId] = row with { Week = week, ClaimedMask = claimed | milestoneBit };
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc/>
    public Task ReleaseClaimAsync(Guid characterId, int week, int milestoneBit, CancellationToken ct = default)
    {
        lock (_gate)
        {
            if (_rows.TryGetValue(characterId, out TowerProgressRecord row) && row.Week == week)
            {
                _rows[characterId] = row with { ClaimedMask = row.ClaimedMask & ~milestoneBit };
            }
        }

        return Task.CompletedTask;
    }
}
