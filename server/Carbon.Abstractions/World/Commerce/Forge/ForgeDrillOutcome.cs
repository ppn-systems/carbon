// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Economy.Gems.Drilling;

namespace Carbon.Abstractions.World.Commerce.Forge;

/// <summary>What a series of attempts at drilling came to (ADR-197).</summary>
/// <param name="Status">Whether an attempt ran, or why none did.</param>
/// <param name="Report">What the series did.</param>
public readonly record struct ForgeDrillOutcome(OpStatus Status, DrillSeriesReport Report);
