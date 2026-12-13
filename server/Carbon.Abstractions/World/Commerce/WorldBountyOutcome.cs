// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Items;

namespace Carbon.Abstractions.World.Commerce;

/// <summary>
/// Outcome of a daily bounty board query, accept, abandon, or claim request (ADR-077).
/// </summary>
/// <param name="Status">Operation status code.</param>
/// <param name="DayNumber">Authoritative world day number for which <paramref name="Entries"/> apply.</param>
/// <param name="Entries">Current daily contract entries in slot order (<c>0..3</c>).</param>
public readonly record struct WorldBountyOutcome(
    OpStatus Status,
    int DayNumber,
    BountyContractEntry[] Entries);
