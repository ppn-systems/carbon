// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Death;

namespace Carbon.Abstractions.World.Snapshots.Player;

/// <summary>A player's death (ADR-031), pushed to that player only. Ids only: the client localizes the text.</summary>
/// <param name="Cause">What killed the player.</param>
/// <param name="KillerArchetypeId">The killing monster's archetype id (0 when not a monster).</param>
/// <param name="KillerNetworkId">The killer's network id (0 when none).</param>
/// <param name="GoldDropped">Gold debited and dropped at the death spot.</param>
/// <param name="LootLifetimeSeconds">How long that gold stays on the ground; 0 when nothing dropped.</param>
/// <param name="ReviveDiamonds">Diamonds a revival on the spot costs; 0 when it is free.</param>
/// <param name="EndedOnDay">The day the character's one life ended on (ADR-202); 0 when it can rise again.</param>
public readonly record struct PlayerDeathSnapshot(DeathCause Cause, ushort KillerArchetypeId, ulong KillerNetworkId, long GoldDropped, ushort LootLifetimeSeconds, int ReviveDiamonds, int EndedOnDay = 0);
