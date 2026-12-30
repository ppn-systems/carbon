// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Common;

namespace Carbon.Abstractions.World.Commerce.Trading;

/// <summary>
/// Outcome of a daily bounty board query, accept, abandon, or claim request (ADR-077).
/// </summary>
/// <param name="Status">Operation status code.</param>
/// <param name="DayNumber">Authoritative world day number for which <paramref name="Entries"/> apply.</param>
/// <param name="Entries">Current daily contract entries in slot order (<c>0..7</c>).</param>
/// <param name="DailyTurnsUsed">Number of daily bounty turns already consumed today.</param>
/// <param name="MaxDailyTurns">Maximum number of daily bounty turns allowed per day.</param>
public readonly record struct WorldBountyOutcome(
    OpStatus Status,
    int DayNumber,
    BountyContractEntry[] Entries,
    byte DailyTurnsUsed = 0,
    byte MaxDailyTurns = BountyTierCatalog.MaxDailyTurns);
