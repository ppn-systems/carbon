// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Water;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// Puts actors in the water: the rig sinks by up to <see cref="MaxSinkFraction"/> of its height, the part of it under
/// the surface takes the water's colour, and foam, rings and bubbles lie where it meets the water. Only the body's own
/// shapes are tinted. What is shown when is decided in <c>Water</c>; nothing is allocated.
/// </summary>
internal static class WadingRenderer
{
    /// <summary>Fraction of the body height an actor sinks at full wading depth.</summary>
    public const float MaxSinkFraction = 0.36f;

    // Depth under which an actor is treated as dry (the very edge of the waterline).
    private const float MinDepth = 0.02f;

    /// <summary>Fraction of the body height a swimmer sinks: head and shoulders stay above the surface (ADR-032).</summary>
    public const float SwimSinkFraction = 0.62f;

    /// <summary>Fraction of the body height a diver is drawn below the surface (ADR-032).</summary>
    public const float DiveSinkFraction = 0.55f;

    /// <summary>Speed above which a body counts as moving through the water.</summary>
    private const float MovingSpeed = 6f;

    // The mouth above the sunk foot, as a share of the body height.
    private const float MouthHeight = 0.72f;

    /// <summary>The per-frame wading state of one actor.</summary>
    /// <param name="Depth">Normalised wading depth (0..1); 1 when swimming or diving.</param>
    /// <param name="Sink">How far the rig is drawn below its foot position, in world units.</param>
    /// <param name="HalfWidth">Half width of the body at the waterline, in world units.</param>
    /// <param name="State">Walking or wading, swimming on the surface, or diving under it (ADR-032).</param>
    /// <param name="BodyHeight">The drawn body height, in world units.</param>
    public readonly record struct Wade(float Depth, float Sink, float HalfWidth, SwimState State = SwimState.Wading, float BodyHeight = 35f)
    {
        /// <summary>Gets a value indicating whether the actor is in the water at all.</summary>
        public bool IsWading => this.Depth > MinDepth;
    }

    /// <summary>Resolves the wading state of an actor standing at <paramref name="position"/>.</summary>
    /// <param name="world">The streaming world.</param>
    /// <param name="position">The actor's centre position (world units).</param>
    /// <param name="bodyHeight">The drawn body height (world units).</param>
    /// <param name="radius">The actor's collision radius.</param>
    /// <returns>The wading state (not wading on dry land, bridges and piers).</returns>
    public static Wade Resolve(ChunkWorld2D world, Vector2 position, float bodyHeight, float radius)
    {
        ArgumentNullException.ThrowIfNull(world);
        float halfWidth = MathF.Max(radius * 1.45f, bodyHeight * 0.27f);
        SwimState state = world.GetSwimStateAt(position);
        if (state is SwimState.Swimming or SwimState.Diving)
        {
            float sink = (state == SwimState.Swimming ? SwimSinkFraction : DiveSinkFraction) * bodyHeight;
            return new Wade(1f, sink, halfWidth, state, bodyHeight);
        }

        float depth = world.GetWaterDepth(position);
        return new Wade(depth, depth * MaxSinkFraction * bodyHeight, halfWidth, depth > MinDepth ? SwimState.Wading : SwimState.Walking, bodyHeight);
    }

    /// <summary>Draws the far half of a body's rings (call before the rig).</summary>
    /// <param name="batch">The world geometry batch.</param>
    /// <param name="foot">The actor's foot position on the water surface.</param>
    /// <param name="wade">The wading state.</param>
    /// <param name="velocity">The actor's velocity (world units per second).</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="seed">Per-actor phase seed.</param>
    /// <param name="feel">What the settings leave of the water.</param>
    public static void DrawBehind(GeometryBatch batch, Vector2 foot, in Wade wade, Vector2 velocity, float time, uint seed, WaterFeel feel)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (wade.IsWading && wade.State != SwimState.Diving && !feel.Plain)
        {
            DrawRings(batch, foot, in wade, velocity, time, seed, feel, near: false);
        }
    }

    /// <summary>
    /// Puts what was drawn since <paramref name="mark"/> (the rig, from <see cref="GeometryBatch.BeginVeil"/>) in the
    /// water, and draws what lies on it (call right after the rig).
    /// </summary>
    /// <param name="batch">The world geometry batch.</param>
    /// <param name="mark">The mark taken before the rig.</param>
    /// <param name="art">Vector art (for the water colour), or <c>null</c>.</param>
    /// <param name="tileSize">World tile size.</param>
    /// <param name="foot">The actor's foot position on the water surface.</param>
    /// <param name="wade">The wading state.</param>
    /// <param name="velocity">The actor's velocity (world units per second).</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="seed">Per-actor phase seed.</param>
    /// <param name="feel">What the settings leave of the water.</param>
    public static void DrawFront(
        GeometryBatch batch,
        int mark,
        IVectorArtLibrary? art,
        float tileSize,
        Vector2 foot,
        in Wade wade,
        Vector2 velocity,
        float time,
        uint seed,
        WaterFeel feel)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!wade.IsWading)
        {
            return;
        }

        ColorRgba water = WaterTint.At(art, foot, tileSize, wade.Depth);
        if (wade.State == SwimState.Diving)
        {
            batch.EndVeil(mark, float.NegativeInfinity, float.PositiveInfinity, water, WaterTint.Diving);
            DrawBreath(batch, foot, in wade, velocity, time, seed, feel);
            return;
        }

        (float left, float right) = batch.TintBelow(mark, foot.Y, water, WaterTint.Under(wade.Depth));
        if (left <= right)
        {
            WaterLine line = WaterLine.Of(left, right, PixelGround.Pixel(batch), time, seed, feel.Still);
            BodyWaterPainter.Line(batch, in line, foot.Y);
        }

        if (!feel.Plain)
        {
            DrawRings(batch, foot, in wade, velocity, time, seed, feel, near: true);
        }
    }

    private static void DrawRings(GeometryBatch batch, Vector2 foot, in Wade wade, Vector2 velocity, float time, uint seed, WaterFeel feel, bool near)
    {
        Span<BodyRing> rings = stackalloc BodyRing[BodyRings.Most];
        int count = BodyRings.Resolve(time, seed, velocity.LengthSquared() > MovingSpeed * MovingSpeed, feel.Still, rings);
        BodyWaterPainter.Rings(batch, foot, wade.HalfWidth, rings[..count], near);
    }

    private static void DrawBreath(GeometryBatch batch, Vector2 foot, in Wade wade, Vector2 velocity, float time, uint seed, WaterFeel feel)
    {
        if (feel.Plain)
        {
            return;
        }

        Span<Bubble> bubbles = stackalloc Bubble[BreathBubbles.Most];
        int count = BreathBubbles.Resolve(time, seed, feel.Still, bubbles);
        float side = velocity.X < -MovingSpeed ? -4f : 4f;
        Vector2 mouth = foot + new Vector2(side, wade.Sink - (wade.BodyHeight * MouthHeight));
        BodyWaterPainter.Bubbles(batch, mouth, bubbles[..count]);
    }
}
