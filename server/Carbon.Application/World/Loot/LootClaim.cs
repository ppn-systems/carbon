// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Loot;

/// <summary>Who may pick up a kill's loot, and for how long it stays on the ground.</summary>
/// <param name="OwnerCharacterId">Character that alone may pick it up while protected (<see cref="Guid.Empty"/> = anyone).</param>
/// <param name="OwnerNetworkId">The owner's player network id at the kill; replicated while the owner is offline.</param>
/// <param name="ProtectedUntilTick">First tick at which anyone may pick it up.</param>
/// <param name="LifetimeTicks">Ticks the loot lies on the ground (renewed after a partial pickup).</param>
internal readonly record struct LootClaim(Guid OwnerCharacterId, ulong OwnerNetworkId, ulong ProtectedUntilTick, ulong LifetimeTicks);
