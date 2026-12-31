// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Building;

/// <summary>What a player asks about sleeping until dawn (ADR-200 D6).</summary>
public interface IWorldSleepService
{
    /// <summary>Asks to sleep the night through, on the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitSleepUntilDawnAsync(ulong connectionId);
}
