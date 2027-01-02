// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Tower;

/// <summary>What the log says of a pay that could not be kept: an operator gives it back from this line.</summary>
internal static partial class TowerPayLog
{
    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Tower pay of character {CharacterId} could not be written back and must be given back by hand: " +
            "floor {Floor} (0 is a claim at the keeper), {Gold} gold, items [{Items}].")]
    public static partial void PayNotHeld(this ILogger logger, Exception ex, Guid characterId, int floor, long gold, string items);
}
