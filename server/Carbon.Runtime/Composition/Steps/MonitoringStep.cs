// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.Commands;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Data;
using Carbon.Application.Social;
using Carbon.Application.World;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Configuration;
using Carbon.Runtime.Launch.Settings;
using Carbon.Runtime.Lifecycle.Operations;
using Carbon.Runtime.Lifecycle.Ticking;
using Carbon.Simulation.Clock;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>Builds the countdown, the status reports, the heartbeat, the backups and the sweep.</summary>
internal static class MonitoringStep
{
    /// <summary>Creates them.</summary>
    public static ServerMonitoring Create(
        ServerSettings settings,
        ServerStores stores,
        ServerWorlds worlds,
        ServerCommunity community,
        CancellationTokenSource stop,
        string? heartbeatFile,
        ILogger logger)
    {
        ServerTexts texts = ServerTexts.Load();
        StopCountdown countdown = Countdown(worlds, community.Chat, texts, stop);
        TickStatistics statistics = new(FixedTickClock.WorldTickRate, TimeProvider.System);
        worlds.Directory.Saves.Observer = statistics;
        HeartbeatFile? heartbeat = settings.Launch.Singleplayer is not null || heartbeatFile is null
            ? null
            : new HeartbeatFile(statistics, heartbeatFile, logger, TimeProvider.System);
        return new ServerMonitoring
        {
            Countdown = countdown,
            Stop = stop,
            Statistics = statistics,
            Heartbeat = heartbeat,
            Status = Status(statistics, worlds, community, logger),
            Backups = Backups(settings.Operations, stores, worlds.Directory, community.Social, texts, stop, logger),
            Sweep = new AuctionRetentionSweep(stores.Database.Auction, logger, TimeProvider.System, stop.Token),
        };
    }

    private static StopCountdown Countdown(ServerWorlds worlds, ChatParts chat, ServerTexts texts, CancellationTokenSource stop)
    {
        StopCountdown countdown = new(
            line => chat.Moderator.BroadcastAnnouncement(string.Empty, line),
            stop.Cancel,
            worlds.Doors,
            texts.Lines("server.stop_in"),
            texts.Lines("server.stop_cancelled"),
            TimeProvider.System);
        return countdown;
    }

    private static ServerStatusReporter Status(TickStatistics statistics, ServerWorlds worlds, ServerCommunity community, ILogger logger) =>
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
        OperationsSettings operations,
        ServerStores stores,
        WorldDirectory world,
        SocialParts social,
        ServerTexts texts,
        CancellationTokenSource stop,
        ILogger logger)
    {
        DatabaseBackup backup = stores.Database.CreateBackup(operations.BackupDirectory, operations.BackupKeep, TimeProvider.System);
        return new DatabaseBackupService(
            backup.WriteAsync,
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
