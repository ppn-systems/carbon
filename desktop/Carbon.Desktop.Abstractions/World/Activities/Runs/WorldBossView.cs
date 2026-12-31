// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.WorldBosses;

namespace Carbon.Desktop.Abstractions.World.Activities.Runs;

/// <summary>The scheduled world boss as the server last described it to this player (ADR-102 D9).</summary>
/// <param name="Phase">Where the turn stands.</param>
/// <param name="NameKey">Localization key of the species' name.</param>
/// <param name="Position">World position of the appearance.</param>
/// <param name="EndsAt">When the announcement or the fight runs out.</param>
/// <param name="HealthPermille">Boss health left, in thousandths.</param>
/// <param name="DamagePermille">The player's damage, in thousandths of the boss's maximum health.</param>
/// <param name="Hits">Blows the player landed.</param>
/// <param name="NearSeconds">Seconds the player spent near the boss.</param>
/// <param name="Qualified">Whether the player has earned a reward.</param>
/// <param name="Gold">Gold paid to the player.</param>
/// <param name="Items">Units of material paid to the player.</param>
/// <param name="NoBuildTiles">Tiles around the appearance where the server refuses to build.</param>
/// <param name="Species">Archetype of the boss, for the signs before it rises.</param>
public readonly record struct WorldBossView(
    WorldBossPhase Phase,
    string NameKey,
    Vector2 Position,
    DateTimeOffset EndsAt,
    int HealthPermille,
    int DamagePermille,
    int Hits,
    int NearSeconds,
    bool Qualified,
    long Gold,
    int Items,
    int NoBuildTiles,
    ushort Species = 0)
{
    /// <summary>Gets whether there is a turn to show.</summary>
    public bool IsShown => this.Phase != WorldBossPhase.None;

    /// <summary>Gets whether the boss has a place to mark on a map.</summary>
    public bool IsOnMap => this.Phase is WorldBossPhase.Announced or WorldBossPhase.Active;

    /// <summary>Whether nothing can be built on the tile while this turn is announced or running.</summary>
    public bool ForbidsBuilding(int tileX, int tileY, float tileSize)
    {
        long dx = tileX - (long)MathF.Floor(this.Position.X / tileSize);
        long dy = tileY - (long)MathF.Floor(this.Position.Y / tileSize);
        return this.IsOnMap && (dx * dx) + (dy * dy) < (long)this.NoBuildTiles * this.NoBuildTiles;
    }
}
