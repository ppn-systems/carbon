// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Maps.Days;

namespace Carbon.Abstractions.Persistence;

/// <summary>Keeps where the day and the sky of each world stand (ADR-200).</summary>
public interface IWorldClockStore
{
    /// <summary>Reads what a world was left with; <see langword="null"/> for a world never saved.</summary>
    Task<WorldClockState?> LoadAsync(string worldId, CancellationToken ct = default);

    /// <summary>Replaces what is kept of a world.</summary>
    Task SaveAsync(string worldId, WorldClockState state, CancellationToken ct = default);
}
