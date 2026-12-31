// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Inventory;

namespace Carbon.Application.World.Replication.Messages.Inventory;

/// <summary>An item about to break, or broken and destroyed, pushed to its owner (ADR-035).</summary>
internal readonly record struct OutboundDurabilityAlert(ulong ConnectionId, DurabilityAlertKind Kind, uint ItemId, byte UpgradeLevel);
