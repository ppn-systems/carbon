// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>
/// Read-only access to killed monsters that are playing their death collapse (ISP sub-view of <see cref="IWorldReadModel"/>).
/// </summary>
public interface IWorldDyingMonsterView
{
    /// <summary>
    /// Copies the live dying-monster entries into <paramref name="destination"/> without allocating.
    /// </summary>
    /// <param name="destination">Caller-owned buffer; entries beyond its length are skipped.</param>
    /// <returns>The number of entries written.</returns>
    int CopyDyingMonstersTo(Span<DyingMonsterView> destination) => 0;
}
