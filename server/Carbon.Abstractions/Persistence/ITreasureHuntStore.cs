// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Persistence;

/// <summary>Store of running treasure hunts, one row per character (<c>treasure_hunts</c>, ADR-088 D9).</summary>
public interface ITreasureHuntStore
{
    /// <summary>Loads the hunt of a character, or <see langword="null"/>.</summary>
    Task<TreasureHuntRecord?> LoadAsync(Guid characterId, CancellationToken ct = default);

    /// <summary>Inserts or replaces a character's hunt.</summary>
    Task UpsertAsync(TreasureHuntRecord record, CancellationToken ct = default);

    /// <summary>Removes a character's hunt; nothing happens when there is none.</summary>
    Task DeleteAsync(Guid characterId, CancellationToken ct = default);
}
