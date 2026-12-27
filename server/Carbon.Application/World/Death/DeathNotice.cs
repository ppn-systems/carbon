// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using System;
using System.Collections.Generic;

namespace Carbon.Application.World.Death;

/// <summary>Tells a player who killed them, what fell and what standing up costs. Call under the world lock.</summary>
internal sealed class DeathNotice(
    OutboundTickBuffer outbound,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    WorldTables tables,
    RevivalPrice price)
{
    public void TellLocked(PlayerState victim, ulong killerNetworkId, DeathCause cause, ushort killerArchetype, long goldDropped)
    {
        // A shot names its shooter's species itself: the shooter may be dead by now.
        if (cause == DeathCause.Monster && killerArchetype == 0 && actorsByNetworkId.TryGetValue(killerNetworkId, out NpcActorProfile killer))
        {
            killerArchetype = killer.ArchetypeId;
        }
        else if (cause == DeathCause.Monster && killerArchetype == 0)
        {
            cause = DeathCause.Unknown;
        }

        ushort lootSeconds = goldDropped > 0L ? (ushort)Math.Clamp(tables.Economy?.Config.DeathPenalty.LootLifetimeSeconds ?? 0f, 0f, ushort.MaxValue) : (ushort)0;
        outbound.Pending.PlayerDeaths.Add(new OutboundPlayerDeath(
            victim.Session.ConnectionId,
            new PlayerDeathSnapshot(cause, killerArchetype, cause == DeathCause.Unknown ? 0UL : killerNetworkId, goldDropped, lootSeconds, price.Diamonds)));
    }
}
