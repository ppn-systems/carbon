// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Persistence;

/// <summary>Keeps what each stored world grows from (ADR-175 D1).</summary>
public interface IWorldSettingsStore
{
    /// <summary>Reads the rows of every world the database knows.</summary>
    Task<IReadOnlyList<WorldSettingsRecord>> LoadAllAsync(CancellationToken ct = default);

    /// <summary>Stores, in one transaction, the worlds the database does not know yet; a stored row is never changed.</summary>
    Task AddAsync(IReadOnlyList<WorldSettingsRecord> worlds, CancellationToken ct = default);
}
