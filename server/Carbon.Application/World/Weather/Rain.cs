// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps;
using Carbon.Maps.Streaming;
using Carbon.Maps.Weather;

namespace Carbon.Application.World.Weather;

/// <summary>
/// Rain over one world (ADR-091 D3): whether it falls, whether a spot lies under the open sky (a tile without a roof) and
/// how far a monster sees there. A roof is looked up only when something is about to happen to an actor, never for every
/// player on every tick. Without weather rules it never rains. Call under the world lock.
/// </summary>
internal sealed class Rain(WeatherRules? rules, WorldEnvironmentState environment, ChunkWorld2D ground, bool isOverworld)
{
    public bool IsRaining => rules is not null && isOverworld && environment.Weather != WeatherKind.Clear;

    /// <summary>Gets the tile size of the ground it rains on.</summary>
    public float TileSize => ground.TileSize;

    public bool IsStorm => this.IsRaining && environment.Weather == WeatherKind.Thunder;

    public bool IsUnderOpenSky(Vector2 position) => !ground.Buildings.Roofs.IsRoofedAt(
        (int)MathF.Floor(position.X / ground.TileSize),
        (int)MathF.Floor(position.Y / ground.TileSize));

    public bool FallsAt(Vector2 position) => this.IsRaining && this.IsUnderOpenSky(position);

    public float DetectionScaleAt(Vector2 position) =>
        this.FallsAt(position) ? rules!.RainMonsterDetectionMultiplier : 1f;
}
