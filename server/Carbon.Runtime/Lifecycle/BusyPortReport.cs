// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Runtime.Networking;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Lifecycle;

/// <summary>Says in one line why a host whose listener could not be bound ends.</summary>
internal static class BusyPortReport
{
    /// <summary>Names the first of <paramref name="ports"/> that is taken, or all of them when none is any more.</summary>
    public static void Write(ILogger logger, IReadOnlyList<ListenerPort> ports)
    {
        ListenerPort? taken = ports.FirstOrDefault(static port => port.IsTaken());
        if (taken is not null)
        {
            logger.LogError(
                "Port {Port} is already in use; stop the program that holds it, or set {Setting} to a free port.",
                taken.Port,
                taken.Setting);
            return;
        }

        if (logger.IsEnabled(LogLevel.Error))
        {
            logger.LogError(
                "A listener port was already in use; check {Ports}.",
                string.Join(", ", ports.Select(static port => $"{port.Port} ({port.Setting})")));
        }
    }
}
