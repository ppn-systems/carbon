// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Runtime.Launch.Settings;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Middleware;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Hosting;
using Nalix.Hosting.Protocols;
using Nalix.Network.Options;
using Nalix.Runtime.Middleware.Standard;

namespace Carbon.Runtime.Composition.Bindings;

/// <summary>How packets come in: the middleware every packet passes and the listeners.</summary>
internal static class DispatchBindings
{
    internal static INetworkApplicationBuilder Configure(
        INetworkApplicationBuilder builder, IReadOnlyList<IPacketMiddleware<IPacket>> probes, ILogger logger) =>
        builder.ConfigureDispatchOptions(o =>
        {
            _ = o.WithMiddleware(new PermissionMiddleware())
                 .WithMiddleware(new RateLimitMiddleware())
                 .WithMiddleware(new TimeoutMiddleware())
                 .WithErrorHandling((ex, opcode) =>
                     logger.LogError(ex, "Dispatch error on opcode 0x{Opcode:X4}", opcode));
            foreach (IPacketMiddleware<IPacket> probe in probes)
            {
                _ = o.WithMiddleware(probe);
            }
        });

    internal static INetworkApplicationBuilder BindTransports(IProtocolBindingBuilder tcpBinding, ListenerSettings listeners)
    {
        if (listeners.TcpPort is ushort tcpPort)
        {
            tcpBinding = tcpBinding.OnPort(tcpPort);
        }

        INetworkApplicationBuilder builder = tcpBinding.Bind()
            .MapDatagram<DefaultProtocol>()
                .OnPort(listeners.UdpPort)
                .Bind();

        if (!listeners.ListensOnWebSocket)
        {
            return builder;
        }

        if (listeners.WebSocketHost is { Length: > 0 } wsHost)
        {
            builder = builder.Configure<NetworkWebSocketOptions>(o => o.Host = wsHost);
        }

        IWebSocketBindingBuilder wsBinding = builder.MapWebSocket<DefaultProtocol>();
        if (listeners.WebSocketPort is ushort wsPort)
        {
            wsBinding = wsBinding.OnPort(wsPort);
        }

        if (listeners.WebSocketPath is { Length: > 0 } wsPath)
        {
            wsBinding = wsBinding.WithPath(wsPath);
        }

        return wsBinding.Bind();
    }
}
