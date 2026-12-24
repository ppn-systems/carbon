// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Figures on the ground, danger zones, status glyphs and falling loot (prompt 146).</summary>
public sealed class ActorsAndLootTests
{
    private const float Pixel = 1f;

    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadOrDefault()!;

    private static RemoteEntityView Drop(ulong id, Vector2 at) =>
        new(id, EntityKind.LootDrop, string.Empty, at, Vector2.Zero, 6f, 0f, 0f, ArchetypeId: 3, LootCount: 1);

    [Theory]
    [InlineData(0.16f, -14f, false, 0f)]
    [InlineData(0.32f, 0f, true, 0f)]
    [InlineData(0.38f, -4f, true, 0.3f)]
    [InlineData(0.48f, -1.5f, true, 0.8f)]
    [InlineData(0.52f, 0f, true, 1f)]
    public void LootMotion_ArcsThenBouncesTwiceThenRaisesItsBeam(float age, float height, bool landed, float beam)
    {
        LootPose pose = LootMotion.Sample(age, 1f);

        pose.Offset.Y.Should().BeApproximately(height, 0.01f);
        pose.Landed.Should().Be(landed);
        pose.Beam.Should().BeApproximately(beam, 0.01f);
    }

    [Fact]
    public void LootSeenWhileTheWorldLoads_LiesStill_AndOneLetGoLaterFalls()
    {
        LootDropTracker tracker = new();
        RemoteEntityView atLoad = Drop(1, new Vector2(20f, 0f));
        RemoteEntityView later = Drop(2, new Vector2(30f, 0f));

        tracker.Observe([atLoad], Vector2.Zero, 10f);
        tracker.Observe([atLoad, later], Vector2.Zero, 10f + LootDropTracker.LoadingSeconds + 0.1f);
        float now = 10f + LootDropTracker.LoadingSeconds + 0.2f;

        tracker.Pose(1, 10.1f, reduceMotion: false).Should().Be(LootPose.Lying);
        tracker.Pose(2, now, reduceMotion: false).Landed.Should().BeFalse("it was let go beside the player");
        tracker.Pose(2, now, reduceMotion: true).Should().Be(LootPose.Lying);
    }

    [Theory]
    [InlineData(40f, 0.5f, true)]
    [InlineData(60f, 0.5f, false)]
    [InlineData(40f, 1.5f, false)]
    public void LootFirstSeenBesideAFreshDeath_Falls(float distance, float after, bool falls)
    {
        LootDropTracker tracker = new();
        Vector2 far = new(1000f, 0f);
        tracker.Observe([], Vector2.Zero, 0f);
        tracker.NoteDeath(9, far, 10f);

        tracker.Observe([Drop(1, far + new Vector2(distance, 0f))], Vector2.Zero, 10f + after);

        tracker.Pose(1, 10f + after + 0.05f, reduceMotion: false).Landed.Should().Be(!falls);
    }

    [Fact]
    public void SixtyFourFallingDrops_AllocateNothing()
    {
        using GeometryCapture capture = new();
        LootDropTracker tracker = new();
        List<RemoteEntityView> drops = [.. Enumerable.Range(1, 64).Select(i => Drop((ulong)i, new Vector2(i * 3f, 0f)))];
        tracker.Observe([], Vector2.Zero, 0f);
        long allocated = -1L;

        _ = capture.Draw(batch =>
        {
            batch.MinLineThickness = Pixel;
            for (int pass = 0; pass < 2; pass++) // the first pass warms the art and the statics up
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                tracker.Observe(drops, Vector2.Zero, 5f + pass);
                for (int i = 0; i < drops.Count; i++)
                {
                    RemoteEntityView drop = drops[i];
                    LootLook look = new(ItemRarity.Legendary, tracker.Pose(drop.NetworkId, 6.4f, false), 6.4f);
                    LootDropRenderer.DrawGround(batch, in drop, in look);
                    LootDropRenderer.Draw(batch, s_art, in drop, in look);
                }

                allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            }
        });

        allocated.Should().Be(0L);
    }

    [Theory]
    [InlineData(ItemRarity.Common, 0f)]
    [InlineData(ItemRarity.Uncommon, 0f)]
    [InlineData(ItemRarity.Rare, 18f)]
    [InlineData(ItemRarity.Epic, 28f)]
    [InlineData(ItemRarity.Legendary, 40f)]
    public void Beam_GrowsWithRarity_AndALockedDropHasNone(ItemRarity rarity, float height)
    {
        using GeometryCapture capture = new();
        RemoteEntityView open = Drop(1, new Vector2(100f, 100f));
        RemoteEntityView locked = open with { IsLootLocked = true };
        LootDropRenderer.BeamOf(rarity).Height.Should().Be(height);

        float Top(RemoteEntityView drop) => capture.Draw(batch =>
        {
            batch.MinLineThickness = Pixel;
            LootDropRenderer.Draw(batch, null, in drop, new LootLook(rarity, LootPose.Lying, 1f, Plain: true));
        }).Min(v => v.Position.Y);

        float lockedTop = Top(locked);
        if (height > 0f)
        {
            Top(open).Should().BeLessThan(lockedTop - height + 12f);
        }
        else
        {
            Top(open).Should().Be(lockedTop);
        }
    }

    [Fact]
    public void StatusGlyphs_AllTogether_KeepToTheQuadBudgetAndEachStillShows()
    {
        using GeometryCapture capture = new();

        IReadOnlyList<VertexColor> Glyphs(ActorVisualEffectMask effects) => capture.Draw(batch =>
        {
            batch.MinLineThickness = Pixel;
            ActorStatusPainter.DrawBehind(batch, new Vector2(100f, 100f), 7f, 35f, effects, 1.3f, 5);
            ActorStatusPainter.Draw(batch, new Vector2(100f, 100f), 7f, 35f, effects, 1.3f, 5);
        });

        (Glyphs(ActorStatusPainter.Glyphs).Count / 4).Should().BeLessThanOrEqualTo(ActorStatusPainter.MaxQuads);
        foreach (ActorVisualEffectMask one in Enum.GetValues<ActorVisualEffectMask>().Where(m => m != 0 && (ActorStatusPainter.Glyphs & m) == m))
        {
            (Glyphs(one).Count / 4).Should().BeInRange(1, ActorStatusPainter.MaxQuads, one.ToString());
        }

        Glyphs(ActorVisualEffectMask.Slowed).Should().BeEmpty("an effect without a glyph draws none");
    }

    [Theory]
    [InlineData(0.5f, false)]
    [InlineData(0.9f, true)]
    public void DangerZone_TurnsItsRimWhiteOnlyInTheLastMoment(float progress, bool warns)
    {
        AttackPhaseView spell = new(AttackKind.Spell, AttackPhase.Windup, progress, new Vector2(100f, 100f), Vector2.UnitX, 30f, 0f, AttackAreaShape.Circle, PhaseSeconds: 0.6f);

        IReadOnlyList<VertexColor> drawn = Zone(spell, default);

        drawn.Any(v => v.Color == GeometryCapture.Packed(new ColorRgba(255, 247, 214, 245))).Should().Be(warns);
    }

    [Theory]
    [InlineData(0f, false, 140)]
    [InlineData(0f, true, 49)]
    [InlineData(0.5f, false, 0)]
    public void Strike_FlashesWhiteForNinetyMilliseconds_FaintWithReducedFlashes(float progress, bool reduceFlashes, int alpha)
    {
        AttackPhaseView strike = new(AttackKind.Spell, AttackPhase.Active, progress, new Vector2(100f, 100f), Vector2.UnitX, 30f, 0f, AttackAreaShape.Circle, PhaseSeconds: 0.3f);

        IReadOnlyList<VertexColor> drawn = Zone(strike, new ImpactFeelOptions(ReduceFlashes: reduceFlashes));

        if (alpha == 0)
        {
            drawn.Should().BeEmpty();
        }
        else
        {
            drawn.Should().NotBeEmpty().And.OnlyContain(v => v.Color == GeometryCapture.Packed(ColorRgba.White.WithAlpha((byte)alpha)));
        }
    }

    [Fact]
    public void DangerZoneRim_IsDashed_UnlessThePresetIsPlain()
    {
        AttackPhaseView spell = new(AttackKind.Spell, AttackPhase.Windup, 0.01f, new Vector2(100f, 100f), Vector2.UnitX, 40f, 0f, AttackAreaShape.Circle, PhaseSeconds: 5f);

        int dashed = Zone(spell, default).Count;
        int plain = Zone(spell, default, plain: true).Count;

        dashed.Should().BeLessThan(plain);
    }

    [Fact]
    public void VillagerMarker_FadesInOnlyWithinTalkingReach()
    {
        using GeometryCapture capture = new();
        GroundMarkerRenderer markers = new();
        ActorFooting footing = new(new Vector2(100f, 100f), 7f, 35f, 0f, default, default, default, default);

        _ = capture.Draw(batch => markers.DrawVillager(batch, 1, in footing, Vector2.Zero, new Vector2(1000f, 0f), 0.06f));
        markers.VillagerShown(1).Should().Be(0f);
        _ = capture.Draw(batch => markers.DrawVillager(batch, 1, in footing, Vector2.Zero, new Vector2(100f, 0f), 0.06f));
        markers.VillagerShown(1).Should().BeApproximately(0.5f, 0.01f);
        _ = capture.Draw(batch => markers.DrawVillager(batch, 1, in footing, Vector2.Zero, new Vector2(100f, 0f), 0.06f));
        markers.VillagerShown(1).Should().Be(1f);
    }

    // Zones lie on the ground: the ground pass draws them before the y-sorted bodies, and no body draws its own.
    [Fact]
    public void DangerZones_AreDrawnBeforeEveryBody()
    {
        string world = Path.Combine(DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory), "desktop", "Carbon.Desktop.Rendering", "World");
        string scene = File.ReadAllText(Path.Combine(world, "WorldSceneRenderer.cs"));

        int ground = scene.IndexOf("_ground.DrawActors(", StringComparison.Ordinal);
        int bodies = scene.IndexOf("this.DrawYSortedPass(", StringComparison.Ordinal);

        ground.Should().BeGreaterThan(0).And.BeLessThan(bodies);
        foreach (string presenter in Directory.GetFiles(Path.Combine(world, "Actors"), "*ActorPresenter.cs"))
        {
            File.ReadAllText(presenter).Should().NotContain("AttackTelegraphRenderer", Path.GetFileName(presenter));
        }
    }

    private static IReadOnlyList<VertexColor> Zone(AttackPhaseView view, ImpactFeelOptions feel, bool plain = false)
    {
        using GeometryCapture capture = new();
        return capture.Draw(batch =>
        {
            batch.MinLineThickness = Pixel;
            AttackTelegraphRenderer.Draw(batch, new Vector2(60f, 100f), in view, 1f, null, feel, plain);
        });
    }
}
