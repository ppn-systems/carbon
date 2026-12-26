// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Inventory;

/// <summary>What a work answers, what follows when it was done, and what it hands to its own telling.</summary>
internal readonly record struct WorkDone<TResult>(WorldMutationOutcome Outcome, BagChange Change = default, TResult Result = default)
    where TResult : struct
{
    /// <summary>Gets whether nothing was done: nothing is marked or told.</summary>
    public bool Refused => this.Outcome.Status != OpStatus.Ok;

    /// <summary>A refusal with no receipt.</summary>
    public static WorkDone<TResult> Refuse(OpStatus status) => new(new WorldMutationOutcome(status, 0U));
}
