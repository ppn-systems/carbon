// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Seasons;

namespace Carbon.BalanceSim;

/// <summary>One event's shop.</summary>
/// <param name="Season">Event.</param>
/// <param name="Tokens">Price of one of each offer.</param>
/// <param name="KillsPerHour">The run's average kill rate.</param>
/// <param name="Hours">Hours of kills that drop the price.</param>
internal sealed record SeasonShopRow(SeasonKind Season, int Tokens, double KillsPerHour, double Hours);
