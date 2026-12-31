// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Hud.Status.Villages;

/// <summary>
/// When the hero has arrived at a village (ADR-152 D5). A village is entered inside its radius and left only
/// <see cref="LeaveMarginTiles"/> beyond it, and the same one is not announced again for <see cref="QuietMinutes"/>.
/// </summary>
internal sealed class VillageArrival(TimeProvider clock)
{
    /// <summary>UI: how many tiles beyond the radius the hero walks before the village counts as left.</summary>
    public const int LeaveMarginTiles = 12;

    /// <summary>UI: how many minutes pass before the same village is announced again.</summary>
    public const int QuietMinutes = 5;

    private readonly Dictionary<(ulong Seed, int X, int Y), long> _announced = [];
    private (ulong Seed, PointOfInterest Village)? _inside;

    /// <summary>
    /// Takes one look at the hero: <paramref name="standing"/> is the village on their tile. Gives <see langword="true"/>
    /// when this arrival is to be announced.
    /// </summary>
    public bool TryArrive(ulong seed, int tileX, int tileY, PointOfInterest? standing, out PointOfInterest village)
    {
        village = default;
        if (_inside is { } inside)
        {
            // The centre is remembered, so that leaving is measured without asking the world again.
            long dx = tileX - inside.Village.TileX;
            long dy = tileY - inside.Village.TileY;
            long edge = inside.Village.Radius + LeaveMarginTiles;
            if (inside.Seed == seed && (dx * dx) + (dy * dy) <= edge * edge)
            {
                return false;
            }

            _inside = null;
        }

        if (standing is not { } found)
        {
            return false;
        }

        _inside = (seed, found);
        long now = clock.GetTimestamp();
        (ulong, int, int) key = (seed, found.TileX, found.TileY);
        if (_announced.TryGetValue(key, out long then) && clock.GetElapsedTime(then, now) < TimeSpan.FromMinutes(QuietMinutes))
        {
            return false;
        }

        _announced[key] = now;
        village = found;
        return true;
    }
}
