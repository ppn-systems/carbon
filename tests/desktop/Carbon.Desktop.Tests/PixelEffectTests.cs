// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Effects of actions, swings and shots, painted in art pixels (docs/art/combat-animation.md §3.6).</summary>
public sealed class PixelEffectTests
{
    private const float ArtPixel = 1.5f;

    private static readonly Lazy<VectorArtLibrary> s_art = new(() =>
        VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory() ?? throw new InvalidOperationException("art root not found")));

    private static readonly Vector2[] s_aims =
    [
        new(1f, 0f), new(1f, 1f), new(0f, 1f), new(-1f, 1f), new(-1f, 0f), new(-1f, -1f), new(0f, -1f), new(1f, -1f),
    ];

    private static CompiledVectorRig Hero => s_art.Value.DefaultCharacterRig ?? throw new InvalidOperationException("hero");

    private static CompiledItemVectorArt Item(uint id) => s_art.Value.TryGetItem(id, out CompiledItemVectorArt? art) ? art : throw new InvalidOperationException($"item {id}");

    private static PixelQuad[] Cast(ActionAnimationKind kind, float progress, float artPixel = ArtPixel, Vector2? aim = null)
    {
        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        PixelSurface surface = new(record, artPixel);
        ActionVfxRenderer.Paint(ref surface, new Vector2(300f, 200f), kind, aim ?? Vector2.UnitX, progress, comboStep: 0, crystalStaff: false);
        return record[..surface.Quads];
    }

    private static PixelQuad[] Trail(uint itemId, ActionAnimationKind kind, float sinceContact, byte upgrade, float artPixel = ArtPixel)
    {
        CompiledItemVectorArt? item = itemId == 0U ? null : Item(itemId);
        HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackTiming.StyleOf(kind, 0));
        float progress = timing.ContactFraction + (sinceContact / timing.Total);
        ActionState action = new(kind, timing.Total, timing.Total * (1f - progress), Vector2.UnitX, itemId, 0);
        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        PixelSurface surface = new(record, artPixel);
        WeaponTrailRenderer.Paint(ref surface, Hero, item, new Vector2(100f, 200f), Direction8.East, in action, upgrade);
        surface.Asked.Should().BeLessThanOrEqualTo(PixelSurface.MaxQuads);
        return record[..surface.Quads];
    }

    private static HashSet<(byte R, byte G, byte B)> Colours(IEnumerable<PixelQuad> quads) =>
        [.. quads.Select(q => (q.Colour.R, q.Colour.G, q.Colour.B))];

    [Theory]
    [InlineData(ArtPixel)]
    [InlineData(0.75f)]
    [InlineData(0f)]
    public void Paint_EveryActionStepAndAim_StaysWithinTheQuadLimit(float artPixel)
    {
        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        foreach (ActionAnimationKind kind in Enum.GetValues<ActionAnimationKind>())
        {
            for (int step = 0; step < 50; step++)
            {
                foreach (Vector2 aim in s_aims)
                {
                    PixelSurface surface = new(record, artPixel);
                    ActionVfxRenderer.Paint(ref surface, Vector2.Zero, kind, aim, step / 50f, comboStep: 1, crystalStaff: true);

                    surface.Asked.Should().BeLessThanOrEqualTo(PixelSurface.MaxQuads, $"{kind} at {step}/50 toward {aim}");
                }
            }
        }
    }

    [Theory]
    [InlineData(ActionAnimationKind.SpinSlash)]
    [InlineData(ActionAnimationKind.FlameBurst)]
    [InlineData(ActionAnimationKind.ArcaneWave)]
    public void Paint_MovesFifteenStepsASecond(ActionAnimationKind kind)
    {
        float step = 1f / (CastFrame.StepsPerSecond * ActionDurations.Seconds(kind));

        PixelQuad[] early = Cast(kind, step * 2.1f);
        PixelQuad[] late = Cast(kind, step * 2.8f);
        PixelQuad[] next = Cast(kind, step * 3.1f);

        late.Should().Equal(early, "nothing moves inside one step");
        next.Should().NotEqual(early);
    }

    [Theory]
    [InlineData(ActionAnimationKind.SpinSlash, 0xFFFFFF, 0xFACC15, 0xB45309)]
    [InlineData(ActionAnimationKind.FlameBurst, 0xFFF3B0, 0xF97316, 0xB91C1C)]
    [InlineData(ActionAnimationKind.LightningStrike, 0xFFFFFF, 0xC4B5FD, 0x7C3AED)]
    [InlineData(ActionAnimationKind.ArcaneWave, 0xF5E8FF, 0xA855F7, 0x581C87)]
    [InlineData(ActionAnimationKind.EarthSlam, 0xFDBA74, 0xB45309, 0x5C3310)]
    [InlineData(ActionAnimationKind.SelfAura, 0xDCFCE7, 0x4ADE80, 0x166534)]
    [InlineData(ActionAnimationKind.GuardAegis, 0xFEF9C3, 0xFACC15, 0x92400E)]
    public void Paint_EachSkillHasItsThreeValues(ActionAnimationKind kind, int core, int middle, int rim)
    {
        HashSet<(byte R, byte G, byte B)> seen = [];
        for (int step = 0; step < 50; step++)
        {
            seen.UnionWith(Colours(Cast(kind, step / 50f)));
        }

        seen.Should().BeEquivalentTo(new[] { core, middle, rim }.Select(c => ((byte)(c >> 16), (byte)(c >> 8), (byte)c)));
    }

    [Fact]
    public void Paint_OnLow_GathersHalfTheMotes()
    {
        CastFrame frame = CastFrame.At(Vector2.Zero, Vector2.UnitX, ActionAnimationKind.SpinSlash, 0f);
        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        PixelSurface high = new(record, ArtPixel);
        PixelSurface low = new(record, 0f);

        CastMotesPainter.Paint(ref high, in frame, new ColorRgba(255, 255, 255));
        CastMotesPainter.Paint(ref low, in frame, new ColorRgba(255, 255, 255));

        low.Quads.Should().BeInRange(1, high.Quads * 2 / 3);
    }

    [Fact]
    public void Trail_HasThreeBands_AndTwoOnLow()
    {
        ColorRgba accent = Item(StarterGameCatalog.IronSword).AccentColor;
        (byte, byte, byte) deep = ((byte)(accent.R * 0.55f), (byte)(accent.G * 0.55f), (byte)(accent.B * 0.55f));

        PixelQuad[] high = Trail(StarterGameCatalog.IronSword, ActionAnimationKind.SwordSlash, 0.01f, upgrade: 0);
        PixelQuad[] low = Trail(StarterGameCatalog.IronSword, ActionAnimationKind.SwordSlash, 0.01f, upgrade: 0, artPixel: 0f);

        Colours(high).Should().BeEquivalentTo([(255, 255, 255), (accent.R, accent.G, accent.B), deep]);
        Colours(low).Should().BeEquivalentTo([(255, 255, 255), (accent.R, accent.G, accent.B)]);
        high.Max(q => q.Colour.A).Should().Be(240);
        WeaponTrailRenderer.LowSamples.Should().Be(10);
    }

    [Fact]
    public void PaintRibbon_Overhead_IsHalfAgainAsThick()
    {
        int plain = RibbonRows(overhead: false, broken: 0f, out _);
        int heavy = RibbonRows(overhead: true, broken: 0f, out _);

        (heavy / (float)plain).Should().BeApproximately(1.5f, 0.12f);
    }

    [Fact]
    public void PaintRibbon_AfterTheStrike_BreaksIntoDashes()
    {
        _ = RibbonRows(overhead: false, broken: 0f, out int solidGaps);
        _ = RibbonRows(overhead: false, broken: 0.3f, out int brokenGaps);

        solidGaps.Should().Be(0);
        brokenGaps.Should().BeGreaterThan(1);
    }

    [Fact]
    public void Punch_ShowsItsStarForTwoStepsFromContact()
    {
        static bool Star(PixelQuad[] quads) => quads.Any(q => q.Colour is { R: 255, G: 255, B: 255 });

        PixelQuad[] atContact = Trail(0U, ActionAnimationKind.Punch, 0.01f, upgrade: 0);
        PixelQuad[] later = Trail(0U, ActionAnimationKind.Punch, WeaponTrailRenderer.StarSeconds + 0.005f, upgrade: 0);

        Star(atContact).Should().BeTrue();
        later.Should().NotBeEmpty("the wedge outlives the star");
        Star(later).Should().BeFalse();
    }

    [Fact]
    public void Projectile_ArrowIsSixCellsWithADarkOutline()
    {
        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        PixelSurface surface = new(record, ArtPixel);

        ProjectileRenderer.Paint(ref surface, new Vector2(300f, 300f), Vector2.UnitX, archetypeId: 1, animTime: 0f);

        PixelQuad[] outline = [.. record[..surface.Quads].Where(q => q.Colour is { R: 31, G: 19, B: 8 })];
        outline.Should().NotBeEmpty();
        (outline.Max(q => q.X + q.Width) - outline.Min(q => q.X)).Should().BeInRange(7, 9, "six cells and the outline round them");
    }

    [Fact]
    public void Projectile_BoltCorePulsesEveryStep()
    {
        static int White(float animTime)
        {
            PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
            PixelSurface surface = new(record, ArtPixel);
            ProjectileRenderer.Paint(ref surface, new Vector2(300f, 300f), Vector2.UnitX, archetypeId: 2, animTime);
            return record[..surface.Quads].Where(q => q.Colour is { R: 255, G: 255, B: 255 }).Sum(q => q.Width * q.Height);
        }

        White(0f).Should().Be(5);
        White(ProjectileRenderer.PulseSeconds * 1.5f).Should().Be(1);
    }

    [Fact]
    public void Paint_SteadyState_AllocatesNothing()
    {
        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        ActionAnimationKind[] kinds = Enum.GetValues<ActionAnimationKind>();
        CompiledVectorRig rig = Hero;
        CompiledItemVectorArt sword = Item(StarterGameCatalog.IronSword);
        HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackStyle.SlashForehand);
        ActionState swing = new(ActionAnimationKind.SwordSlash, timing.Total, timing.Total * (1f - timing.ContactFraction - 0.05f), Vector2.UnitX, StarterGameCatalog.IronSword, 0);

        AllocationResult window = AllocationProbe.Measure(400, warmupIterations: 400, frame =>
        {
            PixelSurface surface = new(record, ArtPixel);
            ActionVfxRenderer.Paint(ref surface, Vector2.Zero, kinds[frame % kinds.Length], Vector2.UnitX, frame % 40 / 40f, comboStep: 0, crystalStaff: false);
            WeaponTrailRenderer.Paint(ref surface, rig, sword, Vector2.Zero, Direction8.East, in swing, upgradeLevel: 0);
            ProjectileRenderer.Paint(ref surface, Vector2.Zero, Vector2.UnitX, archetypeId: 2, animTime: frame * 0.016f);
        });

        window.Bytes.Should().Be(0, $"effects are painted every frame ({window})");
    }

    // A straight ribbon from left (oldest) to right: the rows it spans at its newest end and the empty columns inside it.
    private static int RibbonRows(bool overhead, float broken, out int gaps)
    {
        Span<Vector2> outer = stackalloc Vector2[WeaponTrailRenderer.Samples + 1];
        Span<Vector2> inner = stackalloc Vector2[WeaponTrailRenderer.Samples + 1];
        for (int i = 0; i < outer.Length; i++)
        {
            outer[i] = new Vector2(i * 6f, 0f);
            inner[i] = new Vector2(i * 6f, 30f);
        }

        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        PixelSurface surface = new(record, ArtPixel);
        WeaponTrailRenderer.PaintRibbon(ref surface, inner, outer, (new ColorRgba(100, 100, 200, 190), new ColorRgba(255, 255, 255, 240)), overhead, broken);
        PixelQuad[] quads = record[..surface.Quads];

        HashSet<int> columns = [.. quads.SelectMany(q => Enumerable.Range(q.X, q.Width))];
        gaps = Enumerable.Range(columns.Min(), columns.Max() - columns.Min()).Count(x => !columns.Contains(x));
        return quads.Max(q => q.Y + q.Height) - quads.Min(q => q.Y);
    }
}
