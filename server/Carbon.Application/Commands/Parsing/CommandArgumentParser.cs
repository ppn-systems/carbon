// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Application.Commands.Parsing;

/// <summary>
/// Shared argument parsing and formatting routines used by slash command handlers (ADR-065).
/// </summary>
public static class CommandArgumentParser
{
    /// <summary>Checks whether <paramref name="worldId"/> matches one of the hosted world identifiers.</summary>
    public static bool IsKnownWorldId(IWorldAdminService world, string worldId)
    {
        ArgumentNullException.ThrowIfNull(world);
        IReadOnlyList<string> ids = world.WorldIds;
        for (int i = 0; i < ids.Count; i++)
        {
            if (string.Equals(ids[i], worldId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Formats a floating-point hour value into zero-padded <c>HH:mm</c>.</summary>
    public static string FormatHourClock(string rawHour)
    {
        if (!float.TryParse(rawHour, NumberStyles.Float, CultureInfo.InvariantCulture, out float hour))
        {
            return rawHour;
        }

        float normalized = ((hour % 24f) + 24f) % 24f;
        int wholeHour = (int)MathF.Floor(normalized);
        int mins = (int)MathF.Floor((normalized - wholeHour) * 60f);
        return string.Create(CultureInfo.InvariantCulture, $"{wholeHour:00}:{mins:00}");
    }
}
