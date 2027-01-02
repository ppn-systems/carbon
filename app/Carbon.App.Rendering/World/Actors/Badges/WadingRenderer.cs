// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Water;
using Carbon.App.Rendering.World.Terrain;
using Carbon.App.VectorArt;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.World.Actors.Badges;

/// <summary>
/// Puts actors in the water: the rig sinks by up to <see cref="MaxSinkFraction"/> of its height, the part of it under
/// the surface takes the water's colour, and foam, rings and bubbles lie where it meets the water. Only the body's own
/// shapes are tinted. What is shown when is decided in <c>Water</c>; nothing is allocated.
/// </summary>
internal static class WadingRenderer
{
    /// <summary>Fraction of the body height an actor sinks at full wading depth.</summary>
    public const float MaxSinkFraction = 0.36f;

    // Vertices a rig may need, so that it stays in one piece for the water to tint.
    private const int RigRoom = 8192;

    // Depth under which an actor is treated as dry (the very edge of the waterline).
    private const float MinDepth = 0.02f;

    /// <summary>Fraction of the body height a swimmer sinks: head and shoulders stay above the surface (ADR-032).</summary>
    public const float SwimSinkFraction = 0.62f;

    /// <summary>Fraction of the body height a diver is drawn below the surface (ADR-032).</summary>
    public const float DiveSinkFraction = 0.55f;

    /// <summary>Fraction of the body height a bather is drawn below the water of a hot spring.</summary>
    public const float SpringSinkFraction = 0.34f;

    // The lava's light from below: how high up the body it reaches, and how strongly; and how much of the colour of the
    // melt takes what is under its surface.
    private const float GlowHeight = 0.24f;
    private const float GlowMix = 0.07f;
    private const int GlowSteps = 3;
    private const int CalmSteps = 3;
    private const int AllArcs = (1 << BodyRings.Arcs) - 1;
    private const float MoltenMix = 0.9f;
    private static readonly ColorRgba s_calm = new(0x2A, 0x06, 0x04, 80);
    private static readonly ColorRgba s_glow = new(0xFF, 0x8A, 0x1E, 255);
    private static readonly ColorRgba s_molten = new(0x74, 0x1A, 0x06, 255);

    /// <summary>Speed above which a body counts as moving through the water.</summary>
    private const float MovingFrom = 6f;

    // The mouth above the sunk foot, as a share of the body height.
    private const float MouthHeight = 0.72f;

    // The mouth of a head seen from the side, from its middle, in world units.
    private const float MouthAhead = 4f;

    /// <summary>The per-frame wading state of one actor.</summary>
    /// <param name="Depth">Normalised wading depth (0..1); 1 when swimming or diving.</param>
    /// <param name="Sink">How far the rig is drawn below its foot position, in world units.</param>
    /// <param name="HalfWidth">Half width of the body at the waterline, in world units.</param>
    /// <param name="State">Walking or wading, swimming on the surface, or diving under it (ADR-032).</param>
    /// <param name="BodyHeight">The drawn body height, in world units.</param>
    /// <param name="Down">How far down the diveable water a diver is, 0 to 1.</param>
    /// <param name="InSpring">Stands in the warm water of a hot spring (ADR-213), which hides what is held.</param>
    /// <param name="InLava">Stands in lava (ADR-227 D8): sunk as in water, with fire where the water has foam.</param>
    /// <param name="RingArcs">In lava: which quarters of a ring lie over lava, one bit each (<see cref="BodyRings.Arc"/>).</param>
    /// <param name="Swims">A beast of the lava: nothing under the surface is seen, and it glides with a wake.</param>
    /// <param name="Splash">It has just fallen back into the lava with a blow.</param>
    public readonly record struct Wade(float Depth, float Sink, float HalfWidth, SwimState State = SwimState.Wading, float BodyHeight = 35f, float Down = 0f, bool InSpring = false, bool InLava = false, int RingArcs = 0, bool Swims = false, bool Splash = false)
    {
        /// <summary>Gets a value indicating whether the actor is in the water at all.</summary>
        public bool IsWading => this.Depth > MinDepth;
    }

    /// <summary>Gets the wading state of a bather in a hot spring: in it to the waist.</summary>
    public static Wade Bathing(float bodyHeight, float radius) =>
        new(1f, SpringSinkFraction * bodyHeight, MathF.Max(radius * 1.45f, bodyHeight * 0.27f), SwimState.Wading, bodyHeight, InSpring: true);

    /// <summary>Gets the wading state of a body in lava at a depth of 0 to 1: to the waist at the most.</summary>
    public static Wade Molten(float depth, float bodyHeight, float radius, int ringArcs) =>
        new(depth, depth * MaxSinkFraction * bodyHeight, MathF.Max(radius * 1.45f, bodyHeight * 0.27f),
            depth > MinDepth ? SwimState.Wading : SwimState.Walking, bodyHeight, InLava: true, RingArcs: ringArcs);

    /// <summary>
    /// Gets the state of a beast that swims in lava, with <paramref name="draught"/> of its height under the surface. By
    /// the shore it stands higher, in steps, as it climbs out or slides in.
    /// </summary>
    public static Wade SwimmingMelt(float depth, float draught, float bodyHeight, float radius)
    {
        float share = depth >= 0.6f ? 1f : depth >= 0.4f ? 0.75f : 0.5f;
        return new Wade(depth, share * draught * bodyHeight, MathF.Max(radius * 1.45f, bodyHeight * 0.4f), SwimState.Wading, bodyHeight, InLava: true, Swims: true);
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
        SwimState state = world.Water.GetSwimStateAt(position);
        if (state is SwimState.Swimming or SwimState.Diving)
        {
            float sink = (state == SwimState.Swimming ? SwimSinkFraction : DiveSinkFraction) * bodyHeight;
            float down = state == SwimState.Diving ? DepthLight.ShareOfDeep(world.Water.GetWaterDepthAt(position)) : 0f;
            return new Wade(1f, sink, halfWidth, state, bodyHeight, down);
        }

        float depth = world.Water.GetWaterDepth(position);
        return new Wade(depth, depth * MaxSinkFraction * bodyHeight, halfWidth, depth > MinDepth ? SwimState.Wading : SwimState.Walking, bodyHeight);
    }

    /// <summary>
    /// Marks where a body begins, keeping its rig in one piece for <see cref="DrawFront"/>. Nothing is reserved for a body
    /// the water will not tint, so dry ground costs no room in the batch.
    /// </summary>
    /// <param name="batch">The world geometry batch.</param>
    /// <param name="tinted">Whether <see cref="DrawFront"/> will be called and finds the actor in the water.</param>
    /// <returns>The mark for <see cref="DrawFront"/>.</returns>
    public static int BeginBody(GeometryBatch batch, bool tinted)
    {
        ArgumentNullException.ThrowIfNull(batch);
        return tinted ? batch.BeginVeil(RigRoom) : 0;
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
        if (wade.IsWading && wade.InLava)
        {
            // The melt lies calmer and darker around a body, so that it is found at a glance: in steps, with no edge.
            float widest = wade.RingArcs == AllArcs ? CalmSteps : 1;
            for (int step = (int)widest; step >= 1; step--)
            {
                float across = wade.HalfWidth * (0.6f + (0.9f * step));
                PixelGround.Disk(batch, foot, across, across * 0.45f, s_calm);
            }
        }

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
    /// <param name="mark">What <see cref="BeginBody"/> returned before the rig.</param>
    /// <param name="art">Vector art (for the water colour), or <c>null</c>.</param>
    /// <param name="tileSize">World tile size.</param>
    /// <param name="foot">The actor's foot position on the water surface.</param>
    /// <param name="wade">The wading state.</param>
    /// <param name="velocity">The actor's velocity (world units per second).</param>
    /// <param name="facing">Where the actor faces: a diver breathes from that side of the head.</param>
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
        Direction8 facing,
        float time,
        uint seed,
        WaterFeel feel)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!wade.IsWading)
        {
            return;
        }

        if (wade.InLava)
        {
            DrawInLava(batch, mark, foot, in wade, velocity, time, seed, feel);
            return;
        }

        ColorRgba water = wade.InSpring ? WaterTint.Spring : WaterTint.At(art, foot, tileSize, wade.Depth, wade.Down);
        if (wade.State == SwimState.Diving)
        {
            batch.EndVeil(mark, float.NegativeInfinity, float.PositiveInfinity, water, WaterTint.Diving);
            DrawBreath(batch, foot, in wade, facing, time, seed, feel);
            return;
        }

        (float left, float right) = batch.TintBelow(mark, foot.Y, water, WaterTint.Under(wade.InSpring ? WaterTint.ClearDepth : wade.Depth));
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

    // A swimmer is cut off along a shallow curve as wide as the body is there: what lies under it is not drawn at all.
    private static void DrawSwimmer(
        GeometryBatch batch, int mark, Vector2 foot, in Wade wade, Vector2 velocity, float time, uint seed, WaterFeel feel)
    {
        (float left, float right) = batch.TintBelow(mark, foot.Y, s_molten, 0f);
        bool meets = left <= right;
        Span<Vector2> curve = stackalloc Vector2[SurfaceCurve.Points];
        SurfaceCurve.Fill(curve, meets ? left : foot.X, meets ? right : foot.X, foot.Y, time, seed, feel.Still);
        (float from, float to) = batch.CutBelow(mark, curve);
        if (from <= to)
        {
            BodyLavaPainter.Swim(batch, curve, from, to, velocity, time, seed, feel.Still, wade.Splash);
        }
    }

    // The glow from below takes the body first, then what is under the surface takes the lava's colour.
    private static void DrawInLava(
        GeometryBatch batch, int mark, Vector2 foot, in Wade wade, Vector2 velocity, float time, uint seed, WaterFeel feel)
    {
        // A warm light from below, strongest at the surface and gone at the chest: the face keeps its own colours.
        for (int step = GlowSteps; step >= 1; step--)
        {
            _ = batch.TintBelow(mark, foot.Y - (wade.BodyHeight * GlowHeight * step / GlowSteps), s_glow, GlowMix);
        }

        if (wade.Swims)
        {
            DrawSwimmer(batch, mark, foot, in wade, velocity, time, seed, feel);
            return;
        }

        (float left, float right) = batch.TintBelow(mark, foot.Y, s_molten, MoltenMix);
        if (left > right)
        {
            return;
        }

        WaterLine line = WaterLine.Of(left, right, PixelGround.Pixel(batch), time, seed, feel.Still);
        BodyLavaPainter.Line(batch, in line, foot.Y);
        if (!feel.Plain)
        {
            DrawRings(batch, foot, in wade, velocity, time, seed, feel, near: true);
            BodyLavaPainter.Fire(batch, in line, foot.Y, time, seed, feel.Still);
        }
    }

    private static void DrawRings(GeometryBatch batch, Vector2 foot, in Wade wade, Vector2 velocity, float time, uint seed, WaterFeel feel, bool near)
    {
        Span<BodyRing> rings = stackalloc BodyRing[BodyRings.Most];
        float pace = wade.InLava ? BodyLavaPainter.RingPace : 1f;
        int count = BodyRings.Resolve(time * pace, seed, velocity.LengthSquared() > MovingFrom * MovingFrom, feel.Still, rings);
        if (wade.InLava)
        {
            BodyLavaPainter.Rings(batch, foot, wade.HalfWidth, rings[..count], near, wade.RingArcs);
            return;
        }

        BodyWaterPainter.Rings(batch, foot, wade.HalfWidth, rings[..count], near);
    }

    private static void DrawBreath(GeometryBatch batch, Vector2 foot, in Wade wade, Direction8 facing, float time, uint seed, WaterFeel feel)
    {
        if (feel.Plain)
        {
            return;
        }

        Span<Bubble> bubbles = stackalloc Bubble[BreathBubbles.Most];
        int count = BreathBubbles.Resolve(time, seed, feel.Still, bubbles);
        float side = MouthAhead * facing.ToVector().X;
        Vector2 mouth = foot + new Vector2(side, wade.Sink - (wade.BodyHeight * MouthHeight));
        BodyWaterPainter.Bubbles(batch, mouth, bubbles[..count]);
    }
}
