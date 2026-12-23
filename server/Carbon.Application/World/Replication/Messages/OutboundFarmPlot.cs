// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Application.World.Replication.Messages;

/// <summary>A changed farm plot queued for the players who can see it (ADR-103).</summary>
internal readonly record struct OutboundFarmPlot(int RecipientsOffset, int RecipientsCount, FarmPlotSnapshot Plot);
