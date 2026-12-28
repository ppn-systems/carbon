// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Host.Lifecycle;
using Carbon.Host.Networking;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Composition;

/// <summary>Builds what opens and shuts a local world.</summary>
internal static class LocalNetworkComposition
{
    public static LocalNetworkControl Create(HostWorlds worlds, ILogger logger)
    {
        GuestFarewell farewell = new(new SessionCloser(worlds.Wire.Transports, logger), worlds.Directory, worlds.Directory.Operator);
        return new LocalNetworkControl(worlds.Seats, worlds.Door, farewell, Console.Out.WriteLine, logger);
    }
}
