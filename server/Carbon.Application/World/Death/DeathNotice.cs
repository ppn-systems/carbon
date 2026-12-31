// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Combat;
using Carbon.Contracts.Entities.Death;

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

        int endedOnDay = victim.SourceCharacter.LifeEndedOnDay;
        ushort lootSeconds = goldDropped > 0L ? (ushort)Math.Clamp(tables.DeathPenalty?.LootLifetimeSeconds ?? 0f, 0f, ushort.MaxValue) : (ushort)0;
        outbound.Pending.PlayerDeaths.Add(new OutboundPlayerDeath(
            victim.Session.ConnectionId,
            new PlayerDeathSnapshot(cause, killerArchetype, cause == DeathCause.Unknown ? 0UL : killerNetworkId, goldDropped, lootSeconds, endedOnDay > 0 ? 0 : price.Diamonds, endedOnDay)));
    }

    /// <summary>Tells a character whose life already ended, on coming back, the day it ended on.</summary>
    public void RemindLocked(PlayerState spectator) =>
        outbound.Pending.PlayerDeaths.Add(new OutboundPlayerDeath(
            spectator.Session.ConnectionId,
            new PlayerDeathSnapshot(DeathCause.Unknown, 0, 0UL, 0L, 0, 0, spectator.SourceCharacter.LifeEndedOnDay)));
}
