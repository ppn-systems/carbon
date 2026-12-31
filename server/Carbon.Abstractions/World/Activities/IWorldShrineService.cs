// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Activities;

/// <summary>The shrines of one world (ADR-126).</summary>
public interface IWorldShrineService
{
    /// <summary>Queues starting a prayer at the shrine on the tile for the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitShrinePrayAsync(ulong connectionId, int tileX, int tileY);
}
