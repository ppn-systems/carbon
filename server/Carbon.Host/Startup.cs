// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Infrastructure.Config;
using Carbon.Handlers.Commands;
using Carbon.Handlers.Config;
using Carbon.Handlers.Entities;
using Carbon.Handlers.Identity;
using Carbon.Handlers.Items;
using Carbon.Handlers.Maps;
using Carbon.Handlers.Social;
using Carbon.Host.Configuration;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Configuration;
using Carbon.Maps.Networking;
using Microsoft.Extensions.Logging;
using Nalix.Environment.Configuration;
using Nalix.Environment.Options;
using Nalix.Framework.Memory.Pools;
using Nalix.Hosting;
using Nalix.Hosting.Protocols;
using Nalix.Network.Options;
using Nalix.Runtime.Middleware.Standard;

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
    /// <paramref name="social"/> the friend and guild handlers are not mapped (ADR-060).
    /// </remarks>
    internal static NetworkApplication Build(
        HostRuntimeOptions options,
        IAuthService authService,
        IAuthoritativeWorld world,
        SessionTransportRegistry transportRegistry,
        ILogger logger,
        GameConfigStore? config = null,
        CancellationToken shutdownToken = default,
        IChatService? chat = null,
        ISocialService? social = null,
        IConnectionRoleTracker? roleTracker = null,
        ICommandDispatcher? commandDispatcher = null,
        IOnlinePlayerRoster? commandRoster = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(authService);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(transportRegistry);
        ArgumentNullException.ThrowIfNull(logger);

        ConfigureObjectPools();

        GameConfigStore configStore = config ?? GameConfigStore.CreateEmpty();
        ConfigManifestBroadcaster broadcaster = new(configStore, transportRegistry, logger, shutdownToken: shutdownToken);
        configStore.ManifestChanged += broadcaster.OnManifestChanged;

        INetworkApplicationBuilder builder = NetworkApplication.CreateBuilder()
            .UseLogger(logger)
            .UseSessions()
            .UseGroups()
            .UseTimeSync()
            .UseSystemControl()
            .UseSecureConnections()
            .MapHandlers(() => new IdentityHandlers(authService, world, transportRegistry, configStore, singleplayerLoopbackOnly: options.Singleplayer, roleTracker: roleTracker, commandDispatcher: commandDispatcher))
            .MapHandlers(() => new ConfigHandlers(configStore))
            .MapHandlers(() => new MapHandlers(world, transportRegistry, world))
            .MapHandlers(() => new EntityHandlers(world, transportRegistry))
            .MapHandlers(() => new ItemHandlers(world, transportRegistry))
            .ConfigureDispatchOptions(o =>
            {
                _ = o.WithMiddleware(new PermissionMiddleware())
                     .WithMiddleware(new RateLimitMiddleware())
                     .WithMiddleware(new TimeoutMiddleware())
                     .WithErrorHandling((ex, opcode) =>
                         logger.LogError(ex, "Dispatch error on opcode 0x{Opcode:X4}", opcode));
            });

        if (chat is not null)
        {
            builder = builder.MapHandlers(() => new ChatHandlers(chat, transportRegistry));
        }

        if (social is not null)
        {
            builder = builder.MapHandlers(() => new SocialHandlers(social, transportRegistry));
        }

        if (commandDispatcher is not null && roleTracker is not null && commandRoster is not null)
        {
            builder = builder.MapHandlers(() => new CommandHandlers(commandDispatcher, roleTracker, commandRoster, transportRegistry, () => world.CurrentTick));
        }

        IProtocolBindingBuilder tcpBinding = builder.MapTcp<DefaultProtocol>();
        if (options.TcpPort is ushort tcpPort)
        {
            tcpBinding = tcpBinding.OnPort(tcpPort);
        }

        builder = tcpBinding.Bind()
            .MapDatagram<DefaultProtocol>()
                .OnPort(options.UdpPort)
                .Bind();

        if (options.EnableWebSocket && options.WebSocketPort != 0)
        {
            if (options.WebSocketHost is { Length: > 0 } wsHost)
            {
                builder = builder.Configure<NetworkWebSocketOptions>(o => o.Host = wsHost);
            }

            IWebSocketBindingBuilder wsBinding = builder.MapWebSocket<DefaultProtocol>();
            if (options.WebSocketPort is ushort wsPort)
            {
                wsBinding = wsBinding.OnPort(wsPort);
            }

            if (options.WebSocketPath is { Length: > 0 } wsPath)
            {
                wsBinding = wsBinding.WithPath(wsPath);
            }

            builder = wsBinding.Bind();
        }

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

        _ = manager.Get<ConnectionGuardOptions>();
        manager.UpdateValue<ConnectionGuardOptions>(nameof(ConnectionGuardOptions.MaxConnections), 2000);
        manager.UpdateValue<ConnectionGuardOptions>(nameof(ConnectionGuardOptions.MaxPacketPerSecond), 240);
        manager.UpdateValue<ConnectionGuardOptions>(nameof(ConnectionGuardOptions.MaxErrorThreshold), 50);
        manager.UpdateValue<ConnectionGuardOptions>(nameof(ConnectionGuardOptions.EnableProgressiveBanning), true);

        _ = manager.Get<NetworkWebSocketOptions>();
        manager.UpdateValue<NetworkWebSocketOptions>(nameof(NetworkWebSocketOptions.Host), "localhost");
        manager.UpdateValue<NetworkWebSocketOptions>(nameof(NetworkWebSocketOptions.Port), (ushort)57206);
        manager.UpdateValue<NetworkWebSocketOptions>(nameof(NetworkWebSocketOptions.Path), "/ws/");
        manager.UpdateValue<NetworkWebSocketOptions>(nameof(NetworkWebSocketOptions.MaxMessageSize), 128 * 1024);

        manager.Flush();
        manager.ReloadAll();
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
