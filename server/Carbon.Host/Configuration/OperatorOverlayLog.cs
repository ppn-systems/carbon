// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Infrastructure.Config;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Configuration;

/// <summary>Tells the operator which mod files tried to change a document that is theirs alone.</summary>
internal static class OperatorOverlayLog
{
    /// <summary>Writes one line for each overlay the store left out.</summary>
    public static void Write(GameConfigStore config, ILogger logger)
    {
        foreach (string overlay in config.IgnoredOverlays)
        {
            logger.LogWarning("{Overlay} is ignored: a mod cannot change this file, it is the operator's own.", overlay);
        }
    }
}
