// Copyright (c) 2026 PPN Systems. All rights reserved.

using Microsoft.Extensions.Logging;

namespace Carbon.Host.Composition;

/// <summary>The host's log: one console, every line stamped with the UTC time.</summary>
internal static class HostLoggerFactory
{
    public static ILoggerFactory Create(LogLevel level) =>
        LoggerFactory.Create(builder =>
            builder.SetMinimumLevel(level).AddSimpleConsole(console =>
            {
                console.UseUtcTimestamp = true;
                console.TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z' ";
            }));
}
