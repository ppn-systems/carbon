// Copyright (c) 2026 PPN Systems. All rights reserved.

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

    /// <summary>Gets the local player's line in the water (ADR-083); none when offline.</summary>
    FishingView LocalFishing => default;

    /// <summary>Gets the farm plots the server has told of (ADR-103); none when offline.</summary>
    Farming.FarmPlotStore? FarmPlots => null;

    /// <summary>Gets the local player's base defence battle or its result (ADR-096); none when offline.</summary>
    DefenceView LocalDefence => default;

    /// <summary>Copies the lightning strikes on screen (ADR-091) and returns how many; none when offline.</summary>
    int CopyLightning(System.Span<LightningView> destination) => 0;

    /// <summary>Gets how many strikes have landed and where the latest did, for the sound of it.</summary>
    (uint Count, Vector2 Position) LandedStrikes => default;

    /// <summary>Gets the local player's treasure hunt (ADR-088); default when there is none.</summary>
    TreasureView LocalTreasure => default;

    /// <summary>Gets the scheduled world boss as this player sees it (ADR-102); default between turns.</summary>
    WorldBossView WorldBoss => default;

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

    /// <summary>Drains chunk coordinates invalidated by incoming network prop/structure/delta updates.</summary>
    void DrainDirtyChunks(List<(int ChunkX, int ChunkY)> destination);

    /// <summary>
    /// Drains what live changes altered: chunks whose map picture changed, and chunks whose terrain mesh, and no
    /// neighbour's, has to be baked again.
    /// </summary>
    void DrainChangedChunks(List<(int ChunkX, int ChunkY)> maps, List<(int ChunkX, int ChunkY)> meshes)
    {
    }

    /// <summary>Gets the world danger-zone tier at world tile (<paramref name="tileX"/>, <paramref name="tileY"/>).</summary>
    /// <param name="tileX">World tile X.</param>
    /// <param name="tileY">World tile Y.</param>
    /// <returns>Danger-zone tier index.</returns>
    byte GetZoneTier(int tileX, int tileY) => 0;
}
