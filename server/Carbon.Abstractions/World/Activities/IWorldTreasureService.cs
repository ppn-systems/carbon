// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Activities;

/// <summary>The treasure hunts of one world (ADR-088).</summary>
public interface IWorldTreasureService
{
    /// <summary>Digs for the treasure where the player stands (ADR-088).</summary>
    ValueTask<WorldMutationOutcome> SubmitDigAsync(ulong connectionId);

    /// <summary>Gives the player's hunt up.</summary>
    ValueTask<WorldMutationOutcome> SubmitGiveUpAsync(ulong connectionId);
}
