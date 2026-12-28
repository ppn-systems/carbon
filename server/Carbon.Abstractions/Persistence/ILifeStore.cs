// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Persistence;

/// <summary>The end of a one-life character (ADR-202 D10): written once, ahead of every other save.</summary>
public interface ILifeStore
{
    /// <summary>
    /// Writes that the life of the character ended. It is durable when the task completes, and no later save, of an older
    /// or a newer record, takes it back.
    /// </summary>
    /// <param name="life">Whose life ended, and when.</param>
    /// <param name="ct">Cancellation token.</param>
    Task EndLifeAsync(LifeEnd life, CancellationToken ct = default);
}
