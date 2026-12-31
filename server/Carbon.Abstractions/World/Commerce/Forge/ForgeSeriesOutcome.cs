// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Economy.Enhancement;

namespace Carbon.Abstractions.World.Commerce.Forge;

/// <summary>What the world answers a series of forge attempts with (ADR-197).</summary>
/// <param name="Status"><see cref="OpStatus.Ok"/> once an attempt ran; otherwise why nothing was spent.</param>
/// <param name="Report">What the series did; says nothing unless <paramref name="Status"/> is Ok.</param>
public readonly record struct ForgeSeriesOutcome(OpStatus Status, ForgeSeriesReport Report);
