// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Treasure;
using System.Threading.Tasks;

namespace Carbon.Abstractions.World;

/// <summary>The treasure hunts of one world (ADR-088).</summary>
public interface IWorldTreasureService
{
    /// <summary>Queues digging for the treasure, or giving the hunt up, for the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitTreasureActionAsync(ulong connectionId, TreasureAction action);
}
