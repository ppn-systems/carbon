// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.World;
using Carbon.ConfigStore;
using Carbon.Handlers.Config;
using Carbon.Handlers.Entities;
using Carbon.Handlers.Identity;
using Carbon.Handlers.Items;
using Carbon.Handlers.Maps;
using Carbon.Handlers.Session;
using Carbon.Host.Configuration;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Nalix.Environment.Configuration;
using Nalix.Environment.Options;
using Nalix.Framework.Injection;
using Nalix.Hosting;
using Nalix.Hosting.Protocols;
using Nalix.Network.Options;

namespace Carbon.Host;

/// <summary>
/// Configures dependency registrations, packet handler bindings, security, and network listeners for <c>Carbon.Host</c>.
/// </summary>
internal static class Startup
{
    /// <summary>Builds the configured <see cref="NetworkApplication"/> without starting listeners.</summary>
    /// <remarks>
    /// <paramref name="config"/> is the server-authoritative gameplay config (ADR-014); without one the host serves an
    /// empty manifest. Every reload that changes it pushes the new manifest to all signed-in clients.
    /// </remarks>
    internal static NetworkApplication Build(
        HostRuntimeOptions options,
        IAuthService authService,
        IAuthoritativeWorld world,
        WorldOutboundSink outboundSink,
        SessionTransportRegistry transportRegistry,
        ILogger logger,
        ConfigRepository? config = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(authService);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(outboundSink);
        ArgumentNullException.ThrowIfNull(transportRegistry);
        ArgumentNullException.ThrowIfNull(logger);

        SeedDefaultNetworkOptions(ConfigurationManager.Instance);

        InstanceManager.Instance.Register<IAuthService>(authService);
        InstanceManager.Instance.Register<IAuthoritativeWorld>(world);
        InstanceManager.Instance.Register<IWorldSessionGateway>(world);
        InstanceManager.Instance.Register<IWorldEntityCommandSink>(world);
        InstanceManager.Instance.Register<IWorldInventoryService>(world);
        InstanceManager.Instance.Register<IWorldMapService>(world);
        InstanceManager.Instance.Register<IWorldSimulationLoop>(world);
        InstanceManager.Instance.Register<ISessionTransportRegistry>(transportRegistry);

        ConfigRepository configRepository = config ?? ConfigRepository.CreateEmpty();
        InstanceManager.Instance.Register<ConfigRepository>(configRepository);
        ConfigManifestBroadcaster broadcaster = new(configRepository, transportRegistry, logger);
        configRepository.ManifestChanged += broadcaster.OnManifestChanged;

        INetworkApplicationBuilder builder = NetworkApplication.CreateBuilder()
            .UseLogger(logger)
            .UseSessions()
            .UseTimeSync()
            .UseSystemControl()
            .UseSecureConnections()
            .MapHandlers(typeof(IdentityHandlers))
            .MapHandlers(typeof(ConfigHandlers))
            .MapHandlers(typeof(MapHandlers))
            .MapHandlers(typeof(EntityHandlers))
            .MapHandlers(typeof(ItemHandlers))
            .ConfigureDispatchOptions(o =>
            {
                _ = o.WithErrorHandling((ex, opcode) =>
                    logger.LogError(ex, "Dispatch error on opcode 0x{Opcode:X4}", opcode));
            });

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
            _ = world.LeaveWorld(streamConnectionId);
            _ = ConnectionAuthRegistry.Clear(streamConnectionId);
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
