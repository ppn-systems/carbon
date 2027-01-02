// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Rendering.Atmospherics.Particles;
using Carbon.App.Rendering.Atmospherics.Weather;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Common.Mines;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns.Kinds;

namespace Carbon.App.Rendering.Atmospherics.Biomes;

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
    public const float Overhang = 320f;

    // The share of the snow that falls far off.
    private const float FarSnow = 0.3f;

    // The art pixel of the look, in world units (docs/art/look.md).
    private const float ArtPixel = 1.5f;

    // The view at the resting zoom in a 1280 x 720 window: the counts are written for it.
    private const float ScreenArea = 656f * 369f;

    private static readonly ParticleShed[] s_snow = [new(AmbientParticleKind.Snow, 180)];
    private static readonly ParticleShed[] s_ash = [new(AmbientParticleKind.Ash, 60), new(AmbientParticleKind.Embers, 24)];
    private static readonly ParticleShed[] s_spores = [new(AmbientParticleKind.Spores, 40)];
    private static readonly ParticleShed[] s_petals = [new(AmbientParticleKind.Petals, 28)];
    private static readonly ParticleShed[] s_sand = [new(AmbientParticleKind.Sand, 24)];
    private static readonly ParticleShed[] s_leaves = [new(AmbientParticleKind.Leaves, 14)];
    private static readonly ParticleShed[] s_pollen = [new(AmbientParticleKind.Pollen, 16)];
    private static readonly ParticleShed[] s_none = [];
    private static readonly ParticleShed[] s_deepSpores = [new(AmbientParticleKind.Spores, 56), new(AmbientParticleKind.CaveDrip, 5)];
    private static readonly ParticleShed[] s_deepCrystal = [new(AmbientParticleKind.Glimmer, 30), new(AmbientParticleKind.CaveDrip, 4)];
    private static readonly ParticleShed[] s_deepShore = [new(AmbientParticleKind.Mist, 34), new(AmbientParticleKind.CaveDrip, 10)];
    private static readonly ParticleShed[] s_crypt = [new(AmbientParticleKind.GraveDust, 26), new(AmbientParticleKind.Wisp, 3)];
    private static readonly ParticleShed[] s_tower = [new(AmbientParticleKind.TorchDust, 30)];

    private static readonly ColorRgba s_snowColor = new(0xFF, 0xFF, 0xFF, 255);
    private static readonly ColorRgba s_snowFar = new(0xF0, 0xF5, 0xFF, 235);
    private static readonly ColorRgba s_ashColor = new(0xB4, 0xBA, 0xC8, 240);
    private static readonly ColorRgba s_ashWarm = new(0xFF, 0x96, 0x46, 255);
    private static readonly ColorRgba s_ember = new(0xFF, 0x9A, 0x3C, 245);
    private static readonly ColorRgba s_emberHot = new(0xFF, 0xD2, 0x6E, 255);
    private static readonly ColorRgba s_emberDim = new(0xC8, 0x52, 0x22, 225);
    private static readonly ColorRgba s_spore = new(0xDC, 0xFA, 0x6E, 235);
    private static readonly ColorRgba s_petal = new(0xF4, 0xA5, 0xC4, 235);
    private static readonly ColorRgba s_petalLit = new(0xFF, 0xD6, 0xE4, 240);
    private static readonly ColorRgba s_leaf = new(0x86, 0xA8, 0x4A, 225);
    private static readonly ColorRgba s_leafDry = new(0xC9, 0xA2, 0x4A, 225);
    private static readonly ColorRgba s_pollenColor = new(0xF0, 0xE4, 0x96, 175);
    private static readonly ColorRgba s_drip = new(0xB4, 0xD8, 0xF0, 235);
    private static readonly ColorRgba s_graveDust = new(0xB8, 0xB2, 0xC8, 140);
    private static readonly ColorRgba s_wisp = new(0xA8, 0xF0, 0xE0, 190);
    private static readonly ColorRgba s_torchDust = new(0xFF, 0xD8, 0x9A, 170);
    private static readonly ColorRgba s_glimmer = new(0xE0, 0xD4, 0xFF, 230);
    private static readonly ColorRgba s_mist = new(0x8C, 0xA0, 0xC0, 70);

    /// <summary>
    /// Gets the side of a mote's cell: whole art pixels of the view's grid, never less than the look's art pixel of 1.5
    /// units, so a flake on a 720p window is as large as on a 900p one.
    /// </summary>
    /// <param name="pixel">The view's art pixel (<see cref="WildPixels.Of"/>).</param>
    public static float CellOf(float pixel) => MathF.Ceiling((ArtPixel / pixel) - 0.05f) * pixel;

    /// <summary>Gets what a biome sheds; empty for biomes without ambient particles.</summary>
    public static ReadOnlySpan<ParticleShed> ShedBy(BiomeKind biome)
    {
        if (SnowLand.Is(biome))
        {
            return s_snow;
        }

        return biome switch
        {
            BiomeKind.VolcanicAshland or BiomeKind.SeaOfFire => s_ash,
            BiomeKind.MistySwamp or BiomeKind.TropicalJungle or BiomeKind.GlowcapForest => s_spores,
            BiomeKind.BlossomWoods => s_petals,
            BiomeKind.DuneDesert => s_sand,
            BiomeKind.AncientForest => s_leaves,
            BiomeKind.LushPlains => s_pollen,
            BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.BeachSand or BiomeKind.RedMesa or BiomeKind.Savanna
                or BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks or BiomeKind.SkyAbyss or BiomeKind.Cavern or BiomeKind.SunlessShore or
                BiomeKind.CrystalForest or _ => s_none,
        };
    }

    /// <summary>Gets what hangs and falls in a place under the ground; a rift room's sparks rise from its crack instead.</summary>
    public static ReadOnlySpan<ParticleShed> ShedUnder(UndergroundPlace place, MineKind mine, BiomeKind region = BiomeKind.Cavern) => place switch
    {
        UndergroundPlace.Cave => MineLooks.Of(mine).Sheds,
        UndergroundPlace.Deep => ShedDeep(region),
        UndergroundPlace.Crypt => s_crypt,
        UndergroundPlace.TowerArena => s_tower,
        UndergroundPlace.None or UndergroundPlace.RiftRoom or _ => s_none,
    };

    // Ash over the fire, spores under the caps, winking motes among the crystals and mist on the shore; water drips from
    // every roof but the burning one.
    private static ParticleShed[] ShedDeep(BiomeKind region) =>
        region == BiomeKind.SeaOfFire ? s_ash
        : region == BiomeKind.GlowcapForest ? s_deepSpores
        : region == BiomeKind.CrystalForest ? s_deepCrystal
        : region == BiomeKind.SunlessShore ? s_deepShore
        : s_none;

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
    /// <param name="wind">The wind, which carries what is light.</param>
    /// <param name="reduceMotion">Half the speed.</param>
    /// <param name="reduceFlashes">Embers hold their light.</param>
    public static Particle Sample(
        AmbientParticleKind kind, int squareX, int squareY, int slot, float time, in WindField wind, bool reduceMotion, bool reduceFlashes)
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
        float fall = motion.Fall * (0.8f + (0.4f * variety));
        at.X += wind.Carried(motion.Carry * pace, age / pace) + (MathF.Sin((time * pace * motion.SwayRate) + phase) * motion.Sway);
        at.Y += (fall * age) + (MathF.Cos((time * pace * motion.SwayRate * 0.77f) + phase) * motion.Sway * motion.Bob);

        MoteShape shape = MoteShapes.Of(AmbientAnimator.Hash01(seed, 7));
        float pick = AmbientAnimator.Hash01(seed, 8);
        if (kind == AmbientParticleKind.Snow && pick < FarSnow)
        {
            // A flake far off is one cell.
            shape = MoteShape.Dot;
        }

        // A petal or a leaf tumbles: it turns between its long sides as it falls.
        if (kind is AmbientParticleKind.Petals or AmbientParticleKind.Leaves && shape != MoteShape.Cluster)
        {
            shape = (((int)((time * pace * 3f) + phase)) & 1) == 0 ? MoteShape.Wide : MoteShape.Tall;
        }

        float fade = Math.Clamp(part / 0.12f, 0f, 1f) * Math.Clamp((1f - part) / 0.2f, 0f, 1f);
        ColorRgba color = ColorOf(kind, pick, time * pace, phase, reduceFlashes);
        return new Particle(at, shape, color with { A = (byte)(color.A * fade) }, AmbientAnimator.Hash01(seed, 9));
    }

    /// <summary>Gets the colour of a drop from a cave roof.</summary>
    public static ColorRgba DripColor => s_drip;

    /// <summary>
    /// Gets where the drop of a slot lands this time and how far through its wait it is, 0..1: each falls in its own place
    /// and at its own time.
    /// </summary>
    public static (Vector2 Landing, float Part) Drip(int squareX, int squareY, int slot, float time)
    {
        uint seed = Seed(AmbientParticleKind.CaveDrip, squareX, squareY, slot);
        float wait = 2.2f + (2.4f * AmbientAnimator.Hash01(seed, 2));
        float turns = (time / wait) + AmbientAnimator.Hash01(seed, 3);
        float epoch = MathF.Floor(turns);
        uint born = seed ^ ((uint)(int)epoch * 2654435761u);
        Vector2 landing = new(
            (squareX + AmbientAnimator.Hash01(born, 4)) * GridSize, (squareY + AmbientAnimator.Hash01(born, 5)) * GridSize);
        return (landing, turns - epoch);
    }

    private static uint Seed(AmbientParticleKind kind, int squareX, int squareY, int slot) =>
        WildGrid.Seed(squareX, squareY, unchecked(((uint)kind * 7919u) ^ ((uint)slot * 104729u)));

    private static ColorRgba ColorOf(AmbientParticleKind kind, float pick, float time, float phase, bool reduceFlashes) => kind switch
    {
        AmbientParticleKind.Snow => pick < FarSnow ? s_snowFar : s_snowColor,
        AmbientParticleKind.Ash => pick < 0.125f ? s_ashWarm : s_ashColor,
        AmbientParticleKind.Embers => reduceFlashes ? s_ember : Flicker(time, phase),
        AmbientParticleKind.Spores => s_spore,
        AmbientParticleKind.Petals => pick < 0.35f ? s_petalLit : s_petal,
        AmbientParticleKind.Leaves => pick < 0.3f ? s_leafDry : s_leaf,
        AmbientParticleKind.Pollen => s_pollenColor,
        AmbientParticleKind.CaveDrip => s_drip,
        AmbientParticleKind.GraveDust => s_graveDust,
        AmbientParticleKind.Wisp => s_wisp,
        AmbientParticleKind.TorchDust => s_torchDust,
        AmbientParticleKind.Glimmer => s_glimmer with { A = (byte)(s_glimmer.A * (0.55f + (0.45f * MathF.Sin((time * 1.7f) + phase)))) },
        AmbientParticleKind.Mist => s_mist,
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
        AmbientParticleKind.GraveDust => new(2f, 0f, 9f, 0.35f, 0.8f, 9f),
        AmbientParticleKind.Wisp => new(-6f, 0f, 26f, 0.5f, 0.7f, 9f),
        AmbientParticleKind.TorchDust => new(-4f, 0f, 10f, 0.6f, 0.9f, 6f),
        AmbientParticleKind.Glimmer => new(-2f, 0f, 6f, 0.3f, 0.9f, 7f),
        AmbientParticleKind.Mist => new(0f, 3f, 14f, 0.22f, 0.15f, 12f),
        AmbientParticleKind.None or AmbientParticleKind.Sand or AmbientParticleKind.CaveDrip or _ => new(0f, 0f, 0f, 0f, 0f, 1f),
    };

    private readonly record struct Motion(float Fall, float Carry, float Sway, float SwayRate, float Bob, float Life);
}
