// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Tests;

/// <summary>One sailor on one boat, played by the choreography as the world would, and drawn without a GPU.</summary>
internal sealed class BoatStage
{
    public const ulong Sailor = 77001UL;
    public const uint Rowing = 403U;
    public const uint Sailing = 404U;

    public static readonly ImpactFeelOptions Full = ImpactFeelOptions.Default;
    public static readonly ImpactFeelOptions Reduced = new(ReduceMotion: true);

    public BoatChoreography Choreography { get; } = new();

    public static Vector2 Foot => new(200f, 200f);

    public static CompiledRideArt Boat(uint item) =>
        MountStage.Art.TryGetRide(item, out CompiledRideArt? boat) ? boat : throw new InvalidOperationException($"no boat {item}");

    public BoatScene Frame(
        CompiledRideArt? boat,
        float time,
        Direction8 direction = Direction8.East,
        Vector2 velocity = default,
        ImpactFeelOptions? feel = null,
        bool detailed = true,
        Vector2? foot = null)
    {
        BoatSailor sailor = new(Sailor, boat, foot ?? Foot, direction, velocity);
        return this.Choreography.Prepare(in sailor, feel ?? Full, detailed, time);
    }
}
