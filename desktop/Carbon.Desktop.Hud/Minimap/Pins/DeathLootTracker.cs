// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>Holds the trail to dropped gold, and decides when it is reached or gone (ADR-122 D2).</summary>
internal sealed class DeathLootTracker
{
    /// <summary>The distance at which dropped gold counts as reached.</summary>
    public const float ArrivalTiles = 3f;

    // A sanctuary respawn is heard before the new position: the player still stands on the spot then.
    private bool _armed;

    /// <summary>Gets the trail while it lasts, else <see langword="null"/>.</summary>
    public DeathLootTrail? Trail { get; private set; }

    public void Track(DeathLootTrail trail)
    {
        this.Trail = trail;
        _armed = false;
    }

    public void Drop() => this.Trail = null;

    public bool TryGetTarget(string? boundWorldId, out MapNavigationTarget target)
    {
        if (this.Trail is { } trail && trail.Loot.SecondsLeft is int left and > 0)
        {
            bool here = IsIn(trail, boundWorldId);
            target = new MapNavigationTarget(trail.TileX, trail.TileY, MapPinIconKind.Danger, GameText.Get("world_map.death_marker"), IsDeathMarker: true, left, here ? null : trail.WorldId);
            return true;
        }

        target = default;
        return false;
    }

    /// <summary>
    /// Returns the trail when this call ends it, by expiry or by arrival. Arrival counts only after the player has
    /// been farther from the spot than <see cref="ArrivalTiles"/>, or in another world.
    /// </summary>
    public DeathLootTrail? Advance(Vector2 playerTile, string? boundWorldId, out bool reached)
    {
        reached = false;
        if (this.Trail is not { } trail)
        {
            return null;
        }

        if (trail.Loot.SecondsLeft > 0)
        {
            if (IsIn(trail, boundWorldId) &&
                Vector2.DistanceSquared(playerTile, new Vector2(trail.TileX, trail.TileY)) <= ArrivalTiles * ArrivalTiles)
            {
                if (!_armed)
                {
                    return null;
                }

                reached = true;
            }
            else
            {
                _armed = true;
                return null;
            }
        }

        this.Trail = null;
        return trail;
    }

    public static bool IsIn(DeathLootTrail trail, string? worldId) =>
        string.Equals(trail.WorldId, worldId, StringComparison.OrdinalIgnoreCase);
}
