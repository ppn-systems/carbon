// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Activities;

/// <summary>Fishing in one world (ADR-083).</summary>
public interface IWorldFishingService
{
    /// <summary>Queues a cast of the held rod at a water tile for the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitFishingCastAsync(ulong connectionId, int tileX, int tileY);

    /// <summary>Queues a reel of the running cast for the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitFishingReelAsync(ulong connectionId);

    /// <summary>Queues the next steps of the contest for the next tick (ADR-208).</summary>
    ValueTask<WorldMutationOutcome> SubmitFishFightAsync(ulong connectionId, ushort firstStep, byte count, ulong held);
}
