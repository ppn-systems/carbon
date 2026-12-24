// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Persistence;

/// <summary>Keeps the one row of the world's terrain settings (ADR-128).</summary>
public interface IWorldSettingsStore
{
    /// <summary>Stores <paramref name="candidate"/> when the database has no settings yet; a stored row is never changed.</summary>
    /// <returns>The settings of the database.</returns>
    Task<WorldSettingsRecord> GetOrCreateAsync(WorldSettingsRecord candidate, CancellationToken ct = default);
}
