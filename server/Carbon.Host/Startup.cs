// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Social;
using Carbon.Application.World;
using Carbon.Host.Composition;
using Carbon.Host.Configuration;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Configuration;
using Carbon.Maps.Networking;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions;
using Nalix.Abstractions.Middleware;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.Options;
using Nalix.Environment.Configuration;
using Nalix.Environment.Options;
using Nalix.Framework.Injection;
using Nalix.Framework.Memory.Buffers;
using Nalix.Framework.Memory.Pools;
using Nalix.Hosting;
using Nalix.Hosting.Protocols;
using Nalix.Network.Connections;
using Nalix.Network.Options;
using Carbon.Host.Networking.Columns;

namespace Carbon.Host;

/// <summary>
/// Configures dependency registrations, packet handler bindings, security, and network listeners for <c>Carbon.Host</c>.
/// </summary>
internal static class Startup
{
    /// <summary>Builds the configured <see cref="NetworkApplication"/> without starting listeners.</summary>
    /// <remarks>
    /// <paramref name="config"/> is the server-authoritative gameplay config (ADR-014); without one the host serves an
    /// empty manifest. Every reload that changes it pushes the new manifest to all signed-in clients. Without
    /// <paramref name="chat"/> the chat handlers are not mapped (ADR-058), and without
    /// <paramref name="social"/> the friend and guild handlers are not mapped (ADR-060). <paramref name="probe"/> is for
    /// tests: it sees every packet a handler is about to receive. <paramref name="loopbackOnly"/> is a singleplayer world:
    /// only the local machine signs in.
    /// </remarks>
    internal static NetworkApplication Build(
        ListenerSettings listeners,
        AccountServices accounts,
        WorldDirectory world,
        SessionTransportRegistry transportRegistry,
        ILogger logger,
        GameConfigStore? config = null,
        CancellationToken shutdownToken = default,
        ChatRequestPorts? chat = null,
        ISocialService? social = null,
        IConnectionRoleTracker? roleTracker = null,
        ICommandDispatcher? commandDispatcher = null,
        IOnlinePlayerRoster? commandRoster = null,
        Carbon.Abstractions.Auction.IAuctionService? auction = null,
        IPartyService? party = null,
        Carbon.Abstractions.Mail.IMailService? mail = null,
        IPasswordChangeService? passwords = null,
        IPacketMiddleware<IPacket>? probe = null,
        ICommandAnswerPort? commandAnswers = null,
        bool loopbackOnly = false)
    {
        ArgumentNullException.ThrowIfNull(listeners);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(transportRegistry);
        ArgumentNullException.ThrowIfNull(logger);

        ConfigureObjectPools();

        GameConfigStore configStore = config ?? GameConfigStore.CreateEmpty();
        ConfigManifestBroadcaster broadcaster = new(configStore, transportRegistry, logger, shutdownToken: shutdownToken);
        configStore.ManifestChanged += broadcaster.OnManifestChanged;
        configStore.AssetManifestChanged += broadcaster.OnAssetManifestChanged;

        // No UseSessions, so no transport is ever resumed: a resumed session of the package cannot be signed in to (its
        // frame counts start over and pass for replays), and nothing a closed connection held outlives it.
        INetworkApplicationBuilder builder = NetworkApplication.CreateBuilder()
            .UseLogger(logger)
            .UseGroups()
            .UseTimeSync()
            .UseSystemControl()
            .UseSecureConnections();

        builder = HostStartupBindings.RegisterHandlers(
            builder,
            loopbackOnly,
            accounts,
            world,
            new WorldPorts(world),
            transportRegistry,
            configStore,
            logger,
            chat,
            social,
            roleTracker,
            commandDispatcher,
            commandRoster,
            auction,
            party,
            mail,
            passwords,
            probe,
            commandAnswers,
            shutdownToken);
        // NALIX044 looks for MapTcp only in the method that calls Build.
        builder = HostStartupBindings.BindTransports(builder.MapTcp<DefaultProtocol>(), listeners);

        // Pass on the instances Carbon already resolves: registering another one disposes the previous one, which would
        // drop its connections and split buffers across two pools.
#pragma warning disable CA2000 // InstanceManager owns both and disposes them; Build must not.
        _ = builder
            .UseConnectionHub(InstanceManager.Instance.GetExistingInstance<IConnectionHub>() ?? new ConnectionHub())
            .UseBufferPoolManager(InstanceManager.Instance.GetExistingInstance<IBufferPoolManager>() ?? new BufferPoolManager());
#pragma warning restore CA2000

        transportRegistry.ConfigureStreamClosedCallback(streamConnectionId =>
        {
            roleTracker?.ClearSession(streamConnectionId);
            commandDispatcher?.ClearConnection(streamConnectionId);
            _ = world.LeaveWorld(streamConnectionId);
        });

        return builder.Build();
    }

    /// <summary>
    /// Seeds Carbon's tuned runtime and network defaults into Nalix <see cref="ConfigurationManager"/> on first run
    /// (when the active INI file does not yet exist on disk) without overwriting existing operator edits.
    /// </summary>
    internal static void SeedDefaultNetworkOptions(ConfigurationManager manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        if (ContainsSection(manager.ConfigFilePath, "[HostRuntime]"))
        {
            return;
        }

        _ = manager.Get<HostRuntimeOptions>();

        _ = manager.Get<ConnectionHubOptions>();
        manager.UpdateValue<ConnectionHubOptions>(nameof(ConnectionHubOptions.IsEnableLatency), false);

        _ = manager.Get<NetworkSocketOptions>();
        manager.UpdateValue<NetworkSocketOptions>(nameof(NetworkSocketOptions.Port), (ushort)57207);
        manager.UpdateValue<NetworkSocketOptions>(nameof(NetworkSocketOptions.NoDelay), true);
        manager.UpdateValue<NetworkSocketOptions>(nameof(NetworkSocketOptions.KeepAlive), true);
        manager.UpdateValue<NetworkSocketOptions>(nameof(NetworkSocketOptions.MaxParallel), 4);

        _ = manager.Get<DatagramOptions>();
        manager.UpdateValue<DatagramOptions>(nameof(DatagramOptions.MaxSessions), 2000);
        manager.UpdateValue<DatagramOptions>(nameof(DatagramOptions.TicketLifetimeSeconds), 30);
        manager.UpdateValue<DatagramOptions>(nameof(DatagramOptions.ReceiveWorkers), 2);

        _ = manager.Get<DatagramEngineOptions>();
        manager.UpdateValue<DatagramEngineOptions>(nameof(DatagramEngineOptions.ChannelCount), 8);
        manager.UpdateValue<DatagramEngineOptions>(nameof(DatagramEngineOptions.IdleTimeoutMs), 60_000);
        manager.UpdateValue<DatagramEngineOptions>(nameof(DatagramEngineOptions.UnreliableExpiryMs), 100);

        _ = manager.Get<NetworkWebSocketOptions>();
        manager.UpdateValue<NetworkWebSocketOptions>(nameof(NetworkWebSocketOptions.Host), "localhost");
        manager.UpdateValue<NetworkWebSocketOptions>(nameof(NetworkWebSocketOptions.Port), (ushort)57206);
        manager.UpdateValue<NetworkWebSocketOptions>(nameof(NetworkWebSocketOptions.Path), "/ws/");
        manager.UpdateValue<NetworkWebSocketOptions>(nameof(NetworkWebSocketOptions.MaxMessageSize), 128 * 1024);

        NetworkLimitDefaults.Seed(manager);
        _ = manager.Get<SecurityOptions>();

        manager.Flush();
        WarnAboutPasswordHashing(manager.ConfigFilePath);
        manager.ReloadAll();
    }

    /// <summary>Says in the file what the package's own comment does not: what a change of the count does (ADR-131).</summary>
    private static void WarnAboutPasswordHashing(string filePath)
    {
        List<string> lines = [.. File.ReadAllLines(filePath)];
        int header = lines.FindIndex(static line => line.AsSpan().Trim().SequenceEqual("[Security]"));
        if (header >= 0)
        {
            lines.Insert(header + 1, "; Pbkdf2Iterations may be raised at any time: each password carries its own count and is hashed again at its next right sign-in. Lowering it changes nothing stored.");
            File.WriteAllLines(filePath, lines);
        }
    }

    private static void ConfigureObjectPools()
    {
        _ = ObjectPool.Default.SetMaxCapacity<DeltaColumns>(256);
        _ = ObjectPool.Default.SetMaxCapacity<StatusEffectColumns>(128);
        _ = ObjectPool.Default.SetMaxCapacity<CooldownColumns>(128);
        _ = ObjectPool.Default.SetMaxCapacity<TraderStockColumns>(64);
        _ = ObjectPool.Default.SetMaxCapacity<ChunkDeltaColumns>(64);
    }

    private static bool ContainsSection(string filePath, string sectionHeader)
    {
        if (!File.Exists(filePath))
        {
            return false;
        }

        foreach (string line in File.ReadLines(filePath))
        {
            if (line.AsSpan().Trim().Equals(sectionHeader, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
