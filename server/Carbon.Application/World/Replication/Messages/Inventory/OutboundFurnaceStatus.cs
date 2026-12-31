// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Environment;

namespace Carbon.Application.World.Replication.Messages.Inventory;

/// <summary>A queued <c>FurnaceChangedEvent</c> for one watching player (ADR-053).</summary>
/// <param name="ConnectionId">The watching player's connection.</param>
/// <param name="Status">The furnace state.</param>
internal readonly record struct OutboundFurnaceStatus(ulong ConnectionId, FurnaceStatusSnapshot Status);
