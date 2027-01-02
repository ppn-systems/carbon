// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Combat;

namespace Carbon.Application.World.Replication.Messages.Combat;

/// <summary>A lit charge, sent to a recipient slice after the lock (ADR-228 D10).</summary>
internal readonly record struct OutboundChargeLit(int RecipientsOffset, int RecipientsCount, ChargeLitSnapshot Charge);
