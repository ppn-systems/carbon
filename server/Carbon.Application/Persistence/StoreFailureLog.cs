// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Persistence;

/// <summary>The warning a feature writes when its store fails and play carries on without it.</summary>
internal static partial class StoreFailureLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "{Store} store failed.")]
    public static partial void StoreFailed(this ILogger logger, Exception ex, string store);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Store} store failed (character {CharacterId}).")]
    public static partial void StoreFailed(this ILogger logger, Exception ex, string store, Guid characterId);
}
