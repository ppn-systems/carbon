// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Persistence;

/// <summary>Store of farm plots (ADR-103 D9). <see cref="IWorldRowsStore"/> writes them.</summary>
public interface IFarmPlotStore
{
    /// <summary>Loads every plot of a world.</summary>
    Task<IReadOnlyList<FarmPlotRecord>> LoadAsync(string worldId, CancellationToken ct = default);
}
