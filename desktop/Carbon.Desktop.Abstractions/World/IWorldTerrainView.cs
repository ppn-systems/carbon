// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Lightning;
using Carbon.Desktop.Abstractions.World.Defence;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Abstractions.World.Fishing;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.World.Bosses;
using Carbon.Desktop.Abstractions.World.Treasure;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// Read-only terrain, world streaming, environment, and spatial AoI entity query port (ISP).
/// </summary>
public interface IWorldTerrainView
{
    /// <summary>Gets the chunk world coordinator backing terrain, props, and structures.</summary>
    ChunkWorld2D ChunkWorld { get; }

    /// <summary>Gets the active chunk world safely, or <see langword="null"/> if not entered or logging out.</summary>
    ChunkWorld2D? TryGetChunkWorld() => this.IsReady ? this.ChunkWorld : null;

    /// <summary>Gets the client-side fixed-tick simulation engine.</summary>
    WorldSimulation Simulation { get; }

    /// <summary>Gets the frame-interpolated local player world position (with prediction smoothing).</summary>
    Vector2 LocalPlayerInterpolatedPosition { get; }

    /// <summary>Gets the frame-interpolated local player vertical jump offset in world units.</summary>
    float LocalPlayerJumpHeight => 0f;

    /// <summary>Gets the normalized facing direction of the local player.</summary>
    Vector2 LocalFacingDirection { get; }

    /// <summary>Gets the remote players, monsters, and NPCs currently visible in the Area of Interest.</summary>
    IReadOnlyList<RemoteEntityView> RemoteEntities { get; }

    /// <summary>Gets a value indicating whether the world and local avatar are initialized.</summary>
    bool IsReady { get; }

    /// <summary>Gets the active world seed.</summary>
    ulong WorldSeed { get; }

    /// <summary>Gets the active world zone identifier (ADR-050).</summary>
    string WorldId => "skyhaven";

    /// <summary>Gets sorted canonical world identifiers synced from <c>worlds.json</c> (ADR-065).</summary>
    IReadOnlyList<string> KnownWorldIds => [];

    /// <summary>Gets the ruleset classification of the active world zone (ADR-050).</summary>
    WorldKind WorldKind => WorldKind.TownHub;

    /// <summary>
    /// Gets the authoritative synchronized in-game time-of-day hour (<c>0..24</c>), or <see langword="null"/> when running offline.
    /// </summary>
    float? AuthoritativeTimeHour => null;

    /// <summary>Gets the local player in the water (ADR-032): swim state, depth and oxygen. Dry land when offline.</summary>
    WaterView LocalWater => default;

    /// <summary>
    /// Gets whether the authoritative world time is in the night window (monsters empowered), or <see langword="null"/>
    /// when running offline.
    /// </summary>
    bool? AuthoritativeIsNight => null;

    /// <summary>Gets the server-authoritative weather preset, or <see langword="null"/> when offline/unsynced (ADR-065).</summary>
    WeatherKind? AuthoritativeWeather => null;

    /// <summary>Gets the server-authoritative normalized rain intensity (<c>0..1</c>), or <see langword="null"/> when offline/unsynced (ADR-065).</summary>
    float? AuthoritativeRainIntensity => null;

    /// <summary>Gets the 1-based calendar day number from authoritative server time, or <see langword="null"/> when offline (ADR-068).</summary>
    int? AuthoritativeDayNumber => null;

    /// <summary>Gets the active lunar phase, or <see langword="null"/> when offline (ADR-068).</summary>
    MoonPhase? AuthoritativeMoonPhase => null;

    /// <summary>Gets the active or warning special nocturnal world event (ADR-068).</summary>
    NightEventKind AuthoritativeNightEvent => NightEventKind.None;

    /// <summary>Gets the lifecycle stage of <see cref="AuthoritativeNightEvent"/> (ADR-068).</summary>
    NightEventPhase AuthoritativeNightEventPhase => NightEventPhase.None;

    /// <summary>
    /// Gets whether the client holds the server's state of a chunk, not only what it generated: only then does a tile
    /// that holds nothing mean that nothing stands there.
    /// </summary>
    bool HasServerState(int chunkX, int chunkY) => false;

    /// <summary>Drains chunk coordinates invalidated by incoming network prop/structure/delta updates.</summary>
    void DrainDirtyChunks(List<(int ChunkX, int ChunkY)> destination);

    /// <summary>
    /// Drains what live changes altered: chunks whose map picture changed, chunks whose terrain mesh, and no
    /// neighbour's, has to be baked again, and those of the latter in which a drawn tile itself changed.
    /// </summary>
    void DrainChangedChunks(List<(int ChunkX, int ChunkY)> maps, List<(int ChunkX, int ChunkY)> meshes, List<(int ChunkX, int ChunkY)> tiles)
    {
    }

    /// <summary>Gets the world danger-zone tier at world tile (<paramref name="tileX"/>, <paramref name="tileY"/>).</summary>
    /// <param name="tileX">World tile X.</param>
    /// <param name="tileY">World tile Y.</param>
    /// <returns>Danger-zone tier index.</returns>
    byte GetZoneTier(int tileX, int tileY) => 0;

    /// <summary>Gets the fishing feature.</summary>
    IFishingSession Fishing { get; }

    /// <summary>Gets the farming feature.</summary>
    IFarmingSession Farming { get; }

    /// <summary>Gets the treasure feature.</summary>
    ITreasureSession Treasure { get; }

    /// <summary>Gets the night attack feature.</summary>
    IDefenceSession Defence { get; }

    /// <summary>Gets the lightning feature.</summary>
    ILightningSession Lightning { get; }

    /// <summary>Gets the world boss feature.</summary>
    IWorldBossSession WorldBoss { get; }
}
