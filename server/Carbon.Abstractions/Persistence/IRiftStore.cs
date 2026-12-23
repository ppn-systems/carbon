// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Persistence;

/// <summary>Store of rift progress (ADR-106 D9). Runs in progress are never stored.</summary>
public interface IRiftStore
{
    /// <summary>Loads a character's progress; all zero when there is none.</summary>
    Task<RiftProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default);

    /// <summary>Merges progress into the stored row (<see cref="RiftProgressRecord.Merge"/>), atomically.</summary>
    Task SaveAsync(Guid characterId, RiftProgressRecord progress, CancellationToken ct = default);
}
