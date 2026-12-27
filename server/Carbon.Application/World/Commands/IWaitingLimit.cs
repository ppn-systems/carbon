// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Commands;

/// <summary>A bound on the requests that wait in an <see cref="AnsweredQueue{TRequest, TAnswer}"/>.</summary>
internal interface IWaitingLimit<TRequest, TAnswer>
{
    /// <summary>Gets the answer of a request that found no place.</summary>
    TAnswer WhenFull { get; }

    /// <summary>Takes a place for <paramref name="request"/>; <see langword="false"/> when none is left for it.</summary>
    bool TryTake(TRequest request);

    /// <summary>Gives back the place of a request that no longer waits.</summary>
    void Release(TRequest request);
}
