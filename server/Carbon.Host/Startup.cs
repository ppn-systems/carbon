// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.World;
using Carbon.Handlers.Config;
using Carbon.Handlers.Entities;
using Carbon.Handlers.Identity;
using Carbon.Handlers.Items;
using Carbon.Handlers.Maps;
using Carbon.Handlers.Session;
using Carbon.Host.Configuration;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Configuration;
using Carbon.ConfigStore;
using Microsoft.Extensions.Logging;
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
            .Configure<ConnectionHubOptions>(o => o.IsEnableLatency = false)
            .Configure<NetworkSocketOptions>(o =>
            {
                o.NoDelay = true;
                o.KeepAlive = true;
                o.MaxParallel = 4;
            })
            .Configure<DatagramOptions>(o =>
            {
                o.MaxSessions = 2000;
                o.TicketLifetimeSeconds = 30;
                o.ReceiveWorkers = 2;
            })
            .Configure<DatagramEngineOptions>(o =>
            {
                o.ChannelCount = 8;
                o.IdleTimeoutMs = 60_000;
                o.UnreliableExpiryMs = 100;
            })
            .Configure<ConnectionGuardOptions>(o =>
            {
                o.MaxConnections = 2000;
                o.MaxPacketPerSecond = 240;
                o.MaxErrorThreshold = 50;
                o.EnableProgressiveBanning = true;
            })
            .ConfigureDispatchOptions(o =>
            {
                _ = o.WithErrorHandling((ex, opcode) =>
                    logger.LogError(ex, "Dispatch error on opcode 0x{Opcode:X4}", opcode));
            })
            .MapTcp<DefaultProtocol>()
                .OnPort(options.TcpPort)
                .Bind()
            .MapDatagram<DefaultProtocol>()
                .OnPort(options.UdpPort)
                .Bind();

        if (options.WebSocketPort > 0)
        {
            builder = builder
                .Configure<NetworkWebSocketOptions>(o =>
                {
                    o.Host = options.WebSocketHost;
                    o.Path = options.WebSocketPath;
                    o.Port = options.WebSocketPort;
                    o.MaxMessageSize = 128 * 1024;
                })
                .MapWebSocket<DefaultProtocol>()
                    .OnPort(options.WebSocketPort)
                    .WithPath(options.WebSocketPath)
                    .Bind();
        }

        transportRegistry.ConfigureStreamClosedCallback(streamConnectionId =>
        {
            _ = world.LeaveWorld(streamConnectionId);
            _ = ConnectionAuthRegistry.Clear(streamConnectionId);
        });

        return builder.Build();
    }
}
