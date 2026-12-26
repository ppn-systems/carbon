// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Commands;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Social;
using Carbon.Application.World;
using Carbon.Host.Configuration;
using Carbon.Host.Lifecycle;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Simulation.Clock;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Composition;

/// <summary>Builds the countdown, the status reports, the heartbeat, the backups and the sweep.</summary>
internal static class MonitoringStep
{
    /// <summary>Creates them.</summary>
    public static HostMonitoring Create(
        HostSettings settings, HostStores stores, HostWorlds worlds, HostCommunity community, StopRequest stop, ILogger logger)
    {
        ServerTexts texts = ServerTexts.Load();
        StopCountdown countdown = Countdown(worlds, community.Chat, texts, stop);
        TickStatistics statistics = new(FixedTickClock.WorldTickRate, TimeProvider.System);
        worlds.Directory.Saves.Observer = statistics;
        HeartbeatFile? heartbeat = settings.Launch.Singleplayer is not null
            ? null
            : new HeartbeatFile(statistics, HeartbeatFile.DefaultPath, logger, TimeProvider.System);
        return new HostMonitoring
        {
            Countdown = countdown,
            Statistics = statistics,
            Heartbeat = heartbeat,
            Status = Status(statistics, worlds, community, logger),
            Backups = Backups(settings.Operations, stores, worlds.Directory, community.Social, texts, stop, logger),
            Sweep = new FinishedBusinessSweep(stores.Stores.Auction, stores.Stores.Mail, logger, TimeProvider.System, stop.Token),
        };
    }

    private static StopCountdown Countdown(HostWorlds worlds, ChatParts chat, ServerTexts texts, StopRequest stop)
    {
        StopCountdown countdown = new(
            line => chat.Moderator.BroadcastAnnouncement(string.Empty, line),
            stop.Source.Cancel,
            worlds.Doors,
            texts.Lines("server.stop_in"),
            texts.Lines("server.stop_cancelled"),
            TimeProvider.System);
        stop.WarnThrough(countdown);
        return countdown;
    }

    private static ServerStatusReporter Status(TickStatistics statistics, HostWorlds worlds, HostCommunity community, ILogger logger) =>
        new(
            statistics,
            () =>
            {
                List<OnlinePlayerEntry> players = [];
                community.Chat.Roster.CollectOnlinePlayers(players);
                return players.Count;
            },
            () => worlds.Wire.Transports.ResolveHub()?.Count ?? 0,
            worlds.Directory.Saves.CountUnsaved,
            () => community.Social.Flushing.QueuedSaveCount,
            logger,
            TimeProvider.System);

    private static DatabaseBackupService Backups(
        OperationsOptions operations,
        HostStores stores,
        WorldDirectory world,
        SocialParts social,
        ServerTexts texts,
        StopRequest stop,
        ILogger logger)
    {
        SqliteBackup? backup = stores.Stores.CreateSqliteBackup(operations.BackupDirectory, operations.BackupKeep, TimeProvider.System);
        if (backup is null && operations.BackupInterval > TimeSpan.Zero)
        {
            logger.LogWarning("CARBON_BACKUP_INTERVAL_MINUTES does nothing with PostgreSQL; schedule pg_dump instead (docs/technical/persistence.md).");
        }

        return new DatabaseBackupService(
            backup is null ? null : backup.WriteAsync,
            async ct =>
            {
                await world.FlushDirtyPersistenceAsync(ct).ConfigureAwait(false);
                await social.Flushing.FlushAsync().ConfigureAwait(false);
            },
            texts,
            logger,
            operations.BackupInterval,
            TimeProvider.System,
            stop.Token);
    }
}
