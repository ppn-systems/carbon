// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a hero costs a frame: vertices against the figure before prompt 144, no allocation, less on Low.</summary>
public sealed class HeroFigureBudgetTests
{
    private const float ArtPixel = 1.5f;

    // Head, chest, legs, feet: bare, then one set per style family.
    private static readonly VisualEquipmentLoadout[] s_loadouts =
    [
        default,
        new(13, 14, 15, 16),
        new(314, 315, 316, 317),
        new(17, 18, 19, 20),
        new(318, 319, 320, 321),
        new(322, 323, 324, 325),
        new(21, 22, 312, 313),
    ];

    // Vertices of an idle hero at the start of the clip before prompt 144, facing south, east and north at one art pixel.
    public static TheoryData<string, int, int, int, int> Before => new()
    {
        { "base_hero.cvg.json", 0, 648, 588, 464 },
        { "base_hero.cvg.json", 1, 952, 866, 702 },
        { "base_hero.cvg.json", 3, 930, 826, 672 },
        { "base_hero.cvg.json", 6, 936, 850, 706 },
        { "human_female.cvg.json", 0, 712, 626, 484 },
        { "human_female.cvg.json", 1, 1016, 904, 722 },
        { "human_female.cvg.json", 3, 994, 864, 692 },
        { "human_female.cvg.json", 6, 1000, 888, 726 },
    };

    [Theory]
    [MemberData(nameof(Before))]
    public void Vertices_AHero_GrowsByAtMostFortyPercent(string rig, int loadout, int south, int east, int north)
    {
        using HeadlessGeometry geometry = new(ArtPixel);

        foreach ((Direction8 direction, int before) in new[] { (Direction8.South, south), (Direction8.East, east), (Direction8.North, north) })
        {
            geometry.Clear();
            Draw(geometry, rig, s_loadouts[loadout], direction, 0f);
            geometry.VertexCount.Should().BeLessThanOrEqualTo((int)(before * 1.4f), $"{direction}");
        }
    }

    [Fact]
    public void Vertices_OnLow_DropsTheLightAndShadeStrips()
    {
        using HeadlessGeometry high = new(ArtPixel);
        using HeadlessGeometry low = new();

        Draw(high, "base_hero.cvg.json", s_loadouts[3], Direction8.South, 0f);
        Draw(low, "base_hero.cvg.json", s_loadouts[3], Direction8.South, 0f);

        low.VertexCount.Should().BeLessThan(high.VertexCount);
    }

    [Fact]
    public void DrawEntityRig_AnArmedAndArmouredHero_AllocatesNothing()
    {
        using HeadlessGeometry geometry = new(ArtPixel);
        HeroArt.Library.TryGetItem(3, out CompiledItemVectorArt? sword).Should().BeTrue();
        VisualEquipmentLoadout loadout = s_loadouts[3] with { WeaponId = 3 };

        AllocationResult window = AllocationProbe.Measure(400, warmupIterations: 400, frame =>
        {
            geometry.Clear();
            Direction8 direction = (frame % 3) switch { 0 => Direction8.South, 1 => Direction8.West, _ => Direction8.North };
            Draw(geometry, "base_hero.cvg.json", loadout, direction, frame / 60f, (frame % 2) == 0 ? "walk" : "eat", sword);
        });

        window.Bytes.Should().Be(0, window.ToString());
    }

    private static void Draw(
        HeadlessGeometry geometry,
        string rig,
        VisualEquipmentLoadout loadout,
        Direction8 direction,
        float time,
        string clip = "idle",
        CompiledItemVectorArt? item = null) =>
        VectorRigRenderer.DrawEntityRig(
            geometry.Batch,
            HeroArt.Rig(rig),
            new Vector2(100f, 100f),
            direction,
            clip,
            time,
            isNormalized: false,
            equippedItem: item,
            palette: CharacterPalette.Default,
            equipment: loadout,
            art: HeroArt.Library,
            overlayTime: time);
}
