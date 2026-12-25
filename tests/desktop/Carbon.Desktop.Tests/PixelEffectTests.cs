// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Progression.Skills;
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

    private static readonly Vector2 s_caster = new(300f, 200f);

    private static PixelQuad[] Cast(ActionAnimationKind kind, float progress, float artPixel = ArtPixel, Vector2? aim = null, float impact = 0f)
    {
        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        PixelSurface surface = new(record, artPixel);
        ActionVfxRenderer.Paint(ref surface, s_caster, kind, aim ?? Vector2.UnitX, progress, comboStep: 0, crystalStaff: false, impact);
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

                    PixelSurface far = new(record, artPixel);
                    ActionVfxRenderer.Paint(ref far, Vector2.Zero, kind, aim, step / 50f, comboStep: 1, crystalStaff: true, impactDistance: 260f);
                    far.Asked.Should().BeLessThanOrEqualTo(PixelSurface.MaxQuads, $"{kind} landing far at {step}/50 toward {aim}");
                }
            }
        }
    }

    [Theory]
    [InlineData(ActionAnimationKind.SpinSlash)]
    [InlineData(ActionAnimationKind.FlameBurst)]
    [InlineData(ActionAnimationKind.ArcaneWave)]
    [InlineData(ActionAnimationKind.MonsterSpellCast)]
    [InlineData(ActionAnimationKind.StaffCast)]
    public void Paint_MovesFifteenStepsASecond(ActionAnimationKind kind)
    {
        float step = 1f / (CastFrame.StepsPerSecond * CastFrame.At(Vector2.Zero, Vector2.UnitX, kind, 0f, reduceMotion: false).Duration);

        PixelQuad[] early = Cast(kind, step * 1.1f);
        PixelQuad[] late = Cast(kind, step * 1.8f);
        PixelQuad[] next = Cast(kind, step * 2.1f);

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
    [InlineData(ActionAnimationKind.GuardAegis, 0xFEF9C3, 0xFACC15, 0x92400E, 0x1F1308)]
    [InlineData(ActionAnimationKind.ShadowDash, 0xC4B5FD, 0xA78BFA, 0x8B5CF6)]
    [InlineData(ActionAnimationKind.VolleyShot, 0xF1F5F9, 0xB45309, 0x1F1308, 0xFDE047)]
    public void Paint_EachSkillHasItsThreeValues(ActionAnimationKind kind, int core, int middle, int rim, int extra = -1)
    {
        // The fourth colour is a dark line or a tail beside the three values.
        HashSet<(byte R, byte G, byte B)> seen = [];
        for (int step = 0; step < 50; step++)
        {
            seen.UnionWith(Colours(Cast(kind, step / 50f)));
        }

        seen.Should().BeEquivalentTo(new[] { core, middle, rim, extra }.Where(static c => c >= 0).Select(c => ((byte)(c >> 16), (byte)(c >> 8), (byte)c)));
    }

    [Fact]
    public void Paint_OnLow_GathersHalfTheMotes()
    {
        CastFrame frame = CastFrame.At(Vector2.Zero, Vector2.UnitX, ActionAnimationKind.SpinSlash, 0f, reduceMotion: false);
        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        PixelSurface high = new(record, ArtPixel);
        PixelSurface low = new(record, 0f);

        CastMotesPainter.Paint(ref high, in frame, new ColorRgba(255, 255, 255));
        CastMotesPainter.Paint(ref low, in frame, new ColorRgba(255, 255, 255));

        low.Quads.Should().BeInRange(1, high.Quads * 2 / 3);
    }

    [Fact]
    public void Paint_MotesGatherForTwoSteps()
    {
        static int Motes(float seconds)
        {
            CastFrame frame = CastFrame.At(Vector2.Zero, Vector2.UnitX, ActionAnimationKind.SpinSlash, seconds / ActionDurations.Seconds(ActionAnimationKind.SpinSlash), reduceMotion: false);
            PixelSurface surface = new(new PixelQuad[PixelSurface.MaxQuads], ArtPixel);
            CastMotesPainter.Paint(ref surface, in frame, new ColorRgba(255, 255, 255));
            return surface.Quads;
        }

        Motes(0f).Should().BePositive();
        Motes(1.2f / CastFrame.StepsPerSecond).Should().BePositive();
        Motes(2.2f / CastFrame.StepsPerSecond).Should().Be(0);
    }

    [Fact]
    public void Dash_CopiesFadeByDistance()
    {
        PixelQuad[] quads = Cast(ActionAnimationKind.ShadowDash, 0.5f);

        quads.Where(static q => q.Colour is { R: 196, G: 181, B: 253 }).Should().OnlyContain(static q => q.Colour.A == 120).And.NotBeEmpty();
        quads.Where(static q => q.Colour is { R: 167, G: 139, B: 250 }).Should().OnlyContain(static q => q.Colour.A == 70).And.NotBeEmpty();
        quads.Where(static q => q.Colour is { R: 139, G: 92, B: 246 }).Should().OnlyContain(static q => q.Colour.A == 30).And.NotBeEmpty();
    }

    [Fact]
    public void Volley_ThreeArrowsFanTwelveDegreesApart()
    {
        Vector2 hand = s_caster + new Vector2(0f, -7f);
        float[] angles =
        [
            .. Cast(ActionAnimationKind.VolleyShot, 0.6f)
                .Where(static q => q.Colour is { R: 241, G: 245, B: 249 })
                .Select(q => new Vector2((q.X + (q.Width * 0.5f)) * ArtPixel, (q.Y + (q.Height * 0.5f)) * ArtPixel) - hand)
                .Select(static v => MathF.Atan2(v.Y, v.X) * 180f / MathF.PI),
        ];

        angles.Should().Contain(static a => a < -8f && a > -16f);
        angles.Should().Contain(static a => MathF.Abs(a) < 4f);
        angles.Should().Contain(static a => a > 8f && a < 16f);
        angles.Should().OnlyContain(static a => MathF.Abs(a) < 16f);
    }

    [Fact]
    public void Spin_CrescentsRunFromTheHandsOutToTheirReach()
    {
        static float Extent(float progress)
        {
            Vector2 centre = s_caster + new Vector2(0f, -6f);
            return Cast(ActionAnimationKind.SpinSlash, progress)
                .SelectMany(static q => new[]
                {
                    new Vector2(q.X, q.Y), new Vector2(q.X + q.Width, q.Y),
                    new Vector2(q.X, q.Y + q.Height), new Vector2(q.X + q.Width, q.Y + q.Height),
                })
                .Max(corner => Vector2.Distance(corner * ArtPixel, centre));
        }

        Extent(0f).Should().BeInRange(30f, 50f);
        Extent(0.99f).Should().BeInRange(84f, 104f);
    }

    [Fact]
    public void Lightning_BoltIsGoneAfterItsThirdRedraw()
    {
        static bool Bolt(float step)
        {
            float progress = step / (CastFrame.StepsPerSecond * ActionDurations.Seconds(ActionAnimationKind.LightningStrike));

            // Half way along, clear of the motes at the hand and the forks at the foot.
            return Cast(ActionAnimationKind.LightningStrike, progress)
                .Any(static q => q.X * ArtPixel > s_caster.X + 50f && q.X * ArtPixel < s_caster.X + 110f);
        }

        Bolt(3.1f).Should().BeTrue();
        Bolt(4.1f).Should().BeFalse();
    }

    [Theory]
    [InlineData(60f)]
    [InlineData(240f)]
    public void Lightning_EndsWhereTheCastLands(float distance)
    {
        float far = Cast(ActionAnimationKind.LightningStrike, 0.3f, impact: distance).Max(static q => (q.X + q.Width) * ArtPixel);

        // The forks spread some 30 units round the point of impact.
        (far - s_caster.X).Should().BeInRange(distance, distance + 36f);
    }

    [Theory]
    [InlineData(30f, 40f, 160f, 50f)]
    [InlineData(900f, 0f, 160f, 160f)]
    [InlineData(900f, 0f, 0f, 200f)]
    public void ImpactDistance_IsTheAimPointWithinTheSkillsRange(float x, float y, float range, float expected)
    {
        SkillDefinition thunder = SkillCatalog.Skills.TryGet(SkillCatalog.ThunderstrikeId, out SkillDefinition? found)
            ? found
            : throw new InvalidOperationException("thunderstrike");
        SkillSpec spec = thunder.EvaluateRank(1) with { CastRange = range };

        SkillVfx.ImpactDistance(Vector2.Zero, new Vector2(x, y), thunder, in spec).Should().BeApproximately(expected, 0.01f);
    }

    [Fact]
    public void Aegis_PaintsItsFarShieldsBehindTheFigure()
    {
        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        PixelSurface surface = new(record, ArtPixel);
        ActionVfxRenderer.PaintBehind(ref surface, s_caster, ActionAnimationKind.GuardAegis, 0.4f);
        float waist = (s_caster.Y - 10f) / ArtPixel;

        surface.Quads.Should().BePositive();
        record[..surface.Quads].Should().OnlyContain(q => q.Y < waist, "behind the figure lies the upper half of the ring");
        Cast(ActionAnimationKind.GuardAegis, 0.4f).Should().Contain(q => q.Y > waist);

        PixelSurface other = new(record, ArtPixel);
        ActionVfxRenderer.PaintBehind(ref other, s_caster, ActionAnimationKind.SpinSlash, 0.4f);
        other.Quads.Should().Be(0);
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
