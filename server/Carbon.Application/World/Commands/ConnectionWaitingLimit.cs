// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Commands;

/// <summary>Holds one connection to <see cref="WaitingRequests.Limit"/> waiting requests in one queue (ADR-017 D4).</summary>
/// <param name="connectionOf">Whose request it is.</param>
/// <param name="whenFull">The answer of a request over the limit.</param>
internal sealed class ConnectionWaitingLimit<TRequest, TAnswer>(Func<TRequest, ulong> connectionOf, TAnswer whenFull)
    : IWaitingLimit<TRequest, TAnswer>
{
    private readonly WaitingRequests _waiting = new();

    /// <inheritdoc/>
    public TAnswer WhenFull => whenFull;

    /// <inheritdoc/>
    public bool TryTake(TRequest request) => _waiting.TryTake(connectionOf(request));

    /// <inheritdoc/>
    public void Release(TRequest request) => _waiting.Release(connectionOf(request));
}
