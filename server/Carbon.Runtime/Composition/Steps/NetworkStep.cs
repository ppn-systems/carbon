// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Runtime.Composition.Accounts;
using Carbon.Runtime.Composition.Commands;
using Carbon.Runtime.Composition.Community;
using Carbon.Runtime.Composition.Network;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Launch;
using Carbon.Runtime.Lifecycle;
using Carbon.Runtime.Networking;
using Carbon.Runtime.Networking.Sinks.Commands;
using Microsoft.Extensions.Logging;
using Nalix.Environment.Configuration;
using Nalix.Hosting;
using Nalix.Network.Options;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>Builds the network app over everything a packet can reach; nothing listens yet.</summary>
internal static class NetworkStep
{
    /// <summary>Creates the app. The caller closes what comes back.</summary>
    public static ServerNetwork Build(
        ServerSettings settings,
        ServerWorlds worlds,
        ServerCommunity community,
        ServerAccounts accounts,
        ServerCommands commands,
        ServerHandover handover,
        ILogger logger)
    {
        ServerLaunch launch = settings.Launch;
        (ServerFolders folders, CancellationToken stop, Func<ServerPorts, Task>? onReady) = handover;
        NetworkApplication app = NetworkComposition.Build(
            new NetworkEndpoint(launch.Listeners, stop, [], ObservabilityFor(launch, folders)),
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

        return new ServerNetwork
        {
            App = app,
            Ports = ports,
            Ready = new HostReadyNotice(launch, tcpPort, webSocketPort, launch.Listeners.WebSocketPath ?? webSocket.Path, logger, onReady),
        };
    }

    internal static ObservabilityPaths? ObservabilityFor(ServerLaunch launch, ServerFolders folders) =>
        launch.Singleplayer is null ? folders.Observability : null;
}
