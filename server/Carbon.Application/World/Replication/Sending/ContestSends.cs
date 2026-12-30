// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Replication.Messages.Combat;
using Carbon.Application.World.Replication.Messages.Player;
using Carbon.Application.World.Replication.Messages.Scene;

namespace Carbon.Application.World.Replication.Sending;

/// <summary>How the standing of contests and events is sent: treasure, raids, rifts, tower, bosses, duels and wars.</summary>
internal static class ContestSends
{
    public static void Treasure(in OutboundTreasureStatus m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Treasure.SendTreasureChangedEvent(m.ConnectionId, m.Event, m.Tier, m.CentreX, m.CentreY, m.RadiusTiles);

    public static void Defence(in OutboundDefenceStatus m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Defences.SendDefenceChangedEvent(m.ConnectionId, m.Status);

    public static void Rift(in (ulong ConnectionId, RiftStatusSnapshot Status) m, OutboundBatch _, WorldSinks sinks)
    {
        RiftStatusSnapshot status = m.Status;
        sinks.Rifts.SendRiftChangedEvent(m.ConnectionId, in status);
    }

    public static void Tower(in (ulong ConnectionId, TowerStatusSnapshot Status) m, OutboundBatch _, WorldSinks sinks)
    {
        TowerStatusSnapshot status = m.Status;
        sinks.Towers.SendTowerChangedEvent(m.ConnectionId, in status);
    }

    public static void WorldBoss(in OutboundWorldBossStatus m, OutboundBatch _, WorldSinks sinks)
    {
        WorldBossStatusSnapshot status = m.Status;
        sinks.WorldBoss.SendWorldBossChangedEvent(m.ConnectionId, in status);
    }

    public static void Season(in OutboundSeasonStatus m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Seasons.SendSeasonChangedEvent(m.ConnectionId, m.Season, m.EndsAtUnixSeconds);

    public static void Shrine(in OutboundShrineStatus m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Shrines.SendShrineChangedEvent(m.ConnectionId, m.Phase, m.Used);

    public static void Duel(in OutboundDuelStatus m, OutboundBatch _, WorldSinks sinks)
    {
        DuelStatusSnapshot status = m.Status;
        sinks.Duels.SendDuelChangedEvent(m.ConnectionId, in status);
    }

    public static void GuildWar(in OutboundGuildWarStatus m, OutboundBatch _, WorldSinks sinks)
    {
        GuildWarStatusSnapshot status = m.Status;
        sinks.GuildWars.SendGuildWarChangedEvent(m.ConnectionId, in status);
    }
}
