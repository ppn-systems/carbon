// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using Carbon.Application.Identity.Guests;
using Carbon.Contracts.Common.Discovery;
using Carbon.Contracts.Common.Wire;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Launch;
using Carbon.Runtime.Launch.Settings;
using Carbon.Runtime.Lifecycle.Singleplayer;
using Carbon.Runtime.Networking;
using Microsoft.Extensions.Logging;
using Nalix.Environment.Configuration;
using Nalix.Network.Options;

namespace Carbon.Runtime.Composition.Network;

/// <summary>Builds what opens and shuts a local world.</summary>
internal static class LocalNetworkComposition
{
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The control's End disposes the caller, which disposes the wire.")]
    public static LocalNetworkControl Create(
        ServerWorlds worlds, ServerLaunch launch, Action<bool, IReadOnlyList<string>>? onDoorChanged, ILogger logger)
    {
        SingleplayerSettings own = launch.Singleplayer!;
        Func<IReadOnlyList<IPEndPoint>> targets = own.CallTo is { } callTo ? () => LanBroadcastTargets.Own(callTo) : LanBroadcastTargets.Read;
        LanWorldBeacon caller = new(
            () => new LanCall(
                WireProtocol.Version,
                own.WorldName,
                launch.Listeners.TcpPort ?? ConfigurationManager.Instance.Get<NetworkSocketOptions>().Port,
                (byte)worlds.Seats.Players,
                GuestSeats.MaxPlayers),
            new UdpLanBeaconWire(targets, logger),
            TimeProvider.System,
            logger);
        GuestFarewell farewell = new(new SessionCloser(worlds.Wire.Transports, logger), worlds.Directory, worlds.Directory.Operator);
        return new LocalNetworkControl(worlds.Seats, worlds.Door, farewell, caller, onDoorChanged ?? (static (_, _) => { }), logger);
    }
}
