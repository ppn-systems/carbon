// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using Carbon.Host.Composition.Accounts;
using Carbon.Host.Composition.Commands;
using Carbon.Host.Composition.Community;
using Carbon.Host.Composition.Network;
using Carbon.Host.Composition.Runtime;
using Carbon.Host.Launch;
using Carbon.Host.Lifecycle;
using Carbon.Host.Lifecycle.Shutdown;
using Carbon.Host.Networking;
using Carbon.Host.Networking.Sinks.Commands;
using Microsoft.Extensions.Logging;
using Nalix.Environment.Configuration;
using Nalix.Environment.IO;
using Nalix.Hosting;
using Nalix.Network.Options;
using Nalix.Observability;

namespace Carbon.Host.Composition.Steps;

/// <summary>Builds the network app over everything a packet can reach; nothing listens yet.</summary>
internal static class NetworkStep
{
    /// <summary>Creates the app. The caller closes what comes back.</summary>
    public static HostNetwork Build(
        HostSettings settings,
        HostWorlds worlds,
        HostCommunity community,
        HostAccounts accounts,
        HostCommands commands,
        StopRequest stop,
        ILogger logger)
    {
        ServerLaunch launch = settings.Launch;
        NetworkApplication app = Startup.Build(
            new NetworkEndpoint(launch.Listeners, stop.Token, [], ObservabilityFor(launch)),
            new SignInParts(accounts.Services, accounts.Passwords, worlds.Wire.Transports, worlds.Roles, worlds.Door, worlds.Seats),
            worlds.Directory,
            new CommunityParts(
                new ChatRequestPorts(community.Router, community.Chat.BlockLists, community.Chat.Answers),
                community.Social.Requests,
                community.Party.Service,
                community.Party.Pings,
                community.Auction,
                community.Mail,
                community.Achievements),
            new CommandPorts(commands.Dispatcher, community.Chat.Roster, new CommandAnswerPort(worlds.Wire.Sender)),
            worlds.Config,
            logger);

        ushort tcpPort = launch.Listeners.TcpPort ?? ConfigurationManager.Instance.Get<NetworkSocketOptions>().Port;
        NetworkWebSocketOptions webSocket = ConfigurationManager.Instance.Get<NetworkWebSocketOptions>();
        ushort webSocketPort = !launch.Listeners.ListensOnWebSocket ? (ushort)0 : launch.Listeners.WebSocketPort ?? webSocket.Port;
        List<ListenerPort> ports =
        [
            new(SocketType.Stream, tcpPort, "CARBON_TCP_PORT ([NetworkSocket] Port)"),
            new(SocketType.Dgram, launch.Listeners.UdpPort, "CARBON_UDP_PORT ([HostRuntime] UdpPort)"),
        ];
        if (webSocketPort != 0)
        {
            ports.Add(new(SocketType.Stream, webSocketPort, "CARBON_WS_PORT ([NetworkWebSocket] Port)"));
        }

        return new HostNetwork
        {
            App = app,
            LocalWorld = launch.Singleplayer is not null,
            Ports = ports,
            Ready = new HostReadyNotice(launch, tcpPort, webSocketPort, launch.Listeners.WebSocketPath ?? webSocket.Path, logger),
        };
    }

    internal static ObservabilityPaths? ObservabilityFor(ServerLaunch launch) =>
        launch.Singleplayer is null
            ? new ObservabilityPaths(ObservabilityKey.DefaultPath, Path.Combine(Directories.DataDirectory, "observability-history"))
            : null;
}
