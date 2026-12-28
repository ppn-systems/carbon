// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Persistence;

/// <summary>The end of a one-life character (ADR-202 D10): written once, ahead of every other save.</summary>
public interface ILifeStore
{
    /// <summary>
    /// Writes that the life of the character ended on <paramref name="day"/>. It is durable when the task completes, and
    /// no later save, of an older or a newer record, takes it back.
    /// </summary>
    /// <param name="characterId">The character.</param>
    /// <param name="accountId">The account it belongs to.</param>
    /// <param name="day">The world day, at least 1.</param>
    /// <param name="ct">Cancellation token.</param>
    Task EndLifeAsync(Guid characterId, Guid accountId, int day, CancellationToken ct = default);
}
