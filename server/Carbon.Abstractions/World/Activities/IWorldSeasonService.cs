// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Activities;

/// <summary>What a player asks of the seasonal event of one world (ADR-109). The administrator's switch is on <c>IWorldAdminService</c>.</summary>
public interface IWorldSeasonService
{
    /// <summary>Queues a trade of event tokens at the festival keeper for the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitSeasonExchangeAsync(ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity);
}
