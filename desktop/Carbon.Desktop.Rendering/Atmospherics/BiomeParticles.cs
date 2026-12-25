// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>A kind of particle a biome sheds and how many of it a screen shows on the High preset.</summary>
/// <param name="Kind">The kind.</param>
/// <param name="PerScreen">Particles (sand: streaks) a view of the resting zoom holds.</param>
internal readonly record struct ParticleShed(AmbientParticleKind Kind, int PerScreen);

/// <summary>One particle at a moment: where it is in the world, its cells and its colour.</summary>
/// <param name="Position">The upper left corner of its first cell, before it is snapped to the grid.</param>
/// <param name="Shape">The cells it covers.</param>
/// <param name="Color">Its colour, with the fade of its life.</param>
internal readonly record struct Particle(Vector2 Position, MoteShape Shape, ColorRgba Color);

/// <summary>
/// The air of each land, as particles that live in the world (docs/art/look.md): the world is cut into squares of
/// <see cref="GridSize"/> units and every particle is a pure function of its square, its slot and time, so it falls the
/// same path whether the camera stands or walks. Nothing is stored or allocated. Cosmetic only.
/// </summary>
internal static class BiomeParticles
{
    /// <summary>Side of one square of the grid, in world units.</summary>
    public const float GridSize = 160f;

    /// <summary>How far outside its square a particle can drift.</summary>
    public const float Reach = 320f;

    // The art pixel of the look, in world units (docs/art/look.md).
    private const float ArtPixel = 1.5f;

    // The view at the resting zoom in a 1280 x 720 window: the counts are written for it.
    private const float ScreenArea = 656f * 369f;

    private static readonly ParticleShed[] s_snow = [new(AmbientParticleKind.Snow, 90)];
    private static readonly ParticleShed[] s_ash = [new(AmbientParticleKind.Ash, 60), new(AmbientParticleKind.Embers, 24)];
    private static readonly ParticleShed[] s_spores = [new(AmbientParticleKind.Spores, 40)];
    private static readonly ParticleShed[] s_petals = [new(AmbientParticleKind.Petals, 28)];
    private static readonly ParticleShed[] s_sand = [new(AmbientParticleKind.Sand, 24)];
    private static readonly ParticleShed[] s_leaves = [new(AmbientParticleKind.Leaves, 14)];
    private static readonly ParticleShed[] s_pollen = [new(AmbientParticleKind.Pollen, 16)];
    private static readonly ParticleShed[] s_none = [];

    private static readonly ColorRgba s_snowColor = new(0xE6, 0xEE, 0xF6, 235);
    private static readonly ColorRgba s_snowFar = new(0xB8, 0xC8, 0xE0, 205);
    private static readonly ColorRgba s_ashColor = new(0x6B, 0x72, 0x80, 225);
    private static readonly ColorRgba s_ashWarm = new(0xD6, 0x7A, 0x3E, 235);
    private static readonly ColorRgba s_ember = new(0xFF, 0x9A, 0x3C, 245);
    private static readonly ColorRgba s_emberHot = new(0xFF, 0xD2, 0x6E, 255);
    private static readonly ColorRgba s_emberDim = new(0xC8, 0x52, 0x22, 225);
    private static readonly ColorRgba s_spore = new(0xC8, 0xE6, 0x5A, 150);
    private static readonly ColorRgba s_petal = new(0xF4, 0xA5, 0xC4, 235);
    private static readonly ColorRgba s_petalLit = new(0xFF, 0xD6, 0xE4, 240);
    private static readonly ColorRgba s_leaf = new(0x86, 0xA8, 0x4A, 225);
    private static readonly ColorRgba s_leafDry = new(0xC9, 0xA2, 0x4A, 225);
    private static readonly ColorRgba s_pollenColor = new(0xF0, 0xE4, 0x96, 175);

    /// <summary>
    /// Gets the side of a mote's cell: whole art pixels of the view's grid, never less than the look's art pixel of 1.5
    /// units, so a flake on a 720p window is as large as on a 900p one.
    /// </summary>
    /// <param name="pixel">The view's art pixel (<see cref="WildPixels.Of"/>).</param>
    public static float CellOf(float pixel) => MathF.Ceiling((ArtPixel / pixel) - 0.05f) * pixel;

    /// <summary>Gets what a biome sheds; empty for biomes without ambient particles.</summary>
    public static ReadOnlySpan<ParticleShed> ShedBy(BiomeKind biome)
    {
        if (Precipitation.IsSnowBiome(biome))
        {
            return s_snow;
        }

        return biome switch
        {
            BiomeKind.VolcanicAshland => s_ash,
            BiomeKind.MistySwamp or BiomeKind.TropicalJungle => s_spores,
            BiomeKind.BlossomWoods => s_petals,
            BiomeKind.DuneDesert => s_sand,
            BiomeKind.AncientForest => s_leaves,
            BiomeKind.LushPlains => s_pollen,
            BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.BeachSand or BiomeKind.RedMesa or BiomeKind.Savanna
                or BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks or BiomeKind.SkyAbyss or BiomeKind.Cavern or _ => s_none,
        };
    }

    /// <summary>Gets how many of a shed a view holds: the Low preset a third, reduced motion half.</summary>
    public static float CountFor(int perScreen, GraphicsQuality quality, bool reduceMotion)
    {
        float count = quality == GraphicsQuality.Low ? perScreen / 3f : perScreen;
        return reduceMotion ? count * 0.5f : count;
    }

    /// <summary>
    /// Gets how many slots a square of the grid holds, in parts: a view larger than the resting one (zoomed out) holds
    /// no more than the resting one, so the count on screen never grows.
    /// </summary>
    /// <param name="count">Particles a screen holds (<see cref="CountFor"/>).</param>
    /// <param name="viewArea">The area of the view in square world units.</param>
    public static float SlotsPerSquare(float count, float viewArea) =>
        count * GridSize * GridSize / MathF.Max(ScreenArea, viewArea);

    /// <summary>Gets whether slot <paramref name="slot"/> of a square is taken when it holds <paramref name="slots"/>.</summary>
    public static bool IsTaken(AmbientParticleKind kind, int squareX, int squareY, int slot, float slots) =>
        slot + AmbientAnimator.Hash01(Seed(kind, squareX, squareY, slot), 1) < slots;

    /// <summary>
    /// Gets one particle of a square at <paramref name="time"/>. A particle lives a few seconds, fades in and out and is
    /// born again at another place of its square.
    /// </summary>
    /// <param name="kind">A kind of mote; sand is <see cref="SandStreaks"/>.</param>
    /// <param name="squareX">The square of the grid, east.</param>
    /// <param name="squareY">The square of the grid, south.</param>
    /// <param name="slot">The slot in the square.</param>
    /// <param name="time">The animation clock in seconds.</param>
    /// <param name="rain">Rain intensity, which the wind answers to.</param>
    /// <param name="reduceMotion">Half the speed.</param>
    /// <param name="reduceFlashes">Embers hold their light.</param>
    public static Particle Sample(
        AmbientParticleKind kind, int squareX, int squareY, int slot, float time, float rain, bool reduceMotion, bool reduceFlashes)
    {
        uint seed = Seed(kind, squareX, squareY, slot);
        Motion motion = MotionOf(kind);
        float pace = reduceMotion ? 0.5f : 1f;
        float variety = AmbientAnimator.Hash01(seed, 2);
        float life = motion.Life * (0.75f + (0.5f * variety));
        float turns = (time * pace / life) + AmbientAnimator.Hash01(seed, 3);
        float epoch = MathF.Floor(turns);
        float part = turns - epoch;
        float age = part * life;

        // Born somewhere new in its square each life.
        uint born = seed ^ ((uint)(int)epoch * 2654435761u);
        Vector2 at = new(
            (squareX + AmbientAnimator.Hash01(born, 4)) * GridSize,
            (squareY + AmbientAnimator.Hash01(born, 5)) * GridSize);

        float phase = AmbientAnimator.Hash01(seed, 6) * MathF.Tau;
        float wind = WindField.Strength(time - (age * 0.5f / pace), rain);
        float fall = motion.Fall * (0.8f + (0.4f * variety));
        at.X += (motion.Carry * wind * age) + (MathF.Sin((time * pace * motion.SwayRate) + phase) * motion.Sway);
        at.Y += (fall * age) + (MathF.Cos((time * pace * motion.SwayRate * 0.77f) + phase) * motion.Sway * motion.Bob);

        MoteShape shape = MoteShapes.Of(AmbientAnimator.Hash01(seed, 7));

        // A petal or a leaf tumbles: it turns between its long sides as it falls.
        if (kind is AmbientParticleKind.Petals or AmbientParticleKind.Leaves && shape != MoteShape.Cluster)
        {
            shape = (((int)((time * pace * 3f) + phase)) & 1) == 0 ? MoteShape.Wide : MoteShape.Tall;
        }

        float fade = Math.Clamp(part / 0.12f, 0f, 1f) * Math.Clamp((1f - part) / 0.2f, 0f, 1f);
        ColorRgba color = ColorOf(kind, AmbientAnimator.Hash01(seed, 8), time * pace, phase, reduceFlashes);
        return new Particle(at, shape, color with { A = (byte)(color.A * fade) });
    }

    private static uint Seed(AmbientParticleKind kind, int squareX, int squareY, int slot) =>
        WildGrid.Seed(squareX, squareY, unchecked(((uint)kind * 7919u) ^ ((uint)slot * 104729u)));

    private static ColorRgba ColorOf(AmbientParticleKind kind, float pick, float time, float phase, bool reduceFlashes) => kind switch
    {
        AmbientParticleKind.Snow => pick < 0.3f ? s_snowFar : s_snowColor,
        AmbientParticleKind.Ash => pick < 0.125f ? s_ashWarm : s_ashColor,
        AmbientParticleKind.Embers => reduceFlashes ? s_ember : Flicker(time, phase),
        AmbientParticleKind.Spores => s_spore,
        AmbientParticleKind.Petals => pick < 0.35f ? s_petalLit : s_petal,
        AmbientParticleKind.Leaves => pick < 0.3f ? s_leafDry : s_leaf,
        AmbientParticleKind.Pollen => s_pollenColor,
        AmbientParticleKind.None or AmbientParticleKind.Sand or _ => default,
    };

    private static ColorRgba Flicker(float time, float phase)
    {
        float beat = MathF.Sin((time * 7f) + (phase * 3f));
        if (beat > 0.55f)
        {
            return s_emberHot;
        }

        return beat < -0.55f ? s_emberDim : s_ember;
    }

    // Units a second: how fast it falls (rises when negative), how far the wind carries it, its sway and life.
    private static Motion MotionOf(AmbientParticleKind kind) => kind switch
    {
        AmbientParticleKind.Snow => new(20f, 11f, 5f, 0.9f, 0.3f, 8f),
        AmbientParticleKind.Ash => new(14f, 12f, 4f, 0.6f, 0.4f, 8f),
        AmbientParticleKind.Embers => new(-22f, 7f, 6f, 1.6f, 0.3f, 4f),
        AmbientParticleKind.Spores => new(-3f, 2f, 11f, 0.45f, 0.9f, 10f),
        AmbientParticleKind.Petals => new(15f, 14f, 9f, 1.1f, 0.5f, 8f),
        AmbientParticleKind.Leaves => new(13f, 14f, 10f, 0.8f, 0.4f, 8f),
        AmbientParticleKind.Pollen => new(-2f, 4f, 8f, 0.4f, 0.8f, 10f),
        AmbientParticleKind.None or AmbientParticleKind.Sand or _ => new(0f, 0f, 0f, 0f, 0f, 1f),
    };

    private readonly record struct Motion(float Fall, float Carry, float Sway, float SwayRate, float Bob, float Life);
}
