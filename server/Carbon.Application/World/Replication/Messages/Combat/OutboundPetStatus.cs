// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Entities;

namespace Carbon.Application.World.Replication.Messages.Combat;

/// <summary>A queued <c>PetsChangedEvent</c> for one player (ADR-104).</summary>
internal readonly record struct OutboundPetStatus(ulong ConnectionId, PetStatusSnapshot Status);
