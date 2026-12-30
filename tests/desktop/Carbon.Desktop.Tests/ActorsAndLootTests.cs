// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Items.Definitions;
using Carbon.Maps.Building;
using Carbon.Maps.Streaming;
using Carbon.Testing;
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
        List<RemoteEntityView> drops = [.. Enumerable.Range(1, 64).Select(i => Drop((ulong)i, new Vector2(i * 3f, 0f)) with { LootCount = 10 })];
        tracker.Observe([], Vector2.Zero, 0f);
        AllocationResult allocated = default;
        int pass = 0;

        _ = capture.Draw(batch =>
        {
            batch.MinLineThickness = Pixel;
            allocated = AllocationProbe.Measure(1, warmupIterations: 60, _ =>
            {
                tracker.Observe(drops, Vector2.Zero, 5f + Math.Min(pass++, 1));
                for (int i = 0; i < drops.Count; i++)
                {
                    RemoteEntityView drop = drops[i];
                    LootLook look = new(ItemRarity.Legendary, tracker.Pose(drop.NetworkId, 6.4f, false), 6.4f);
                    LootDropRenderer.DrawGround(batch, in drop, in look);
                    LootDropRenderer.Draw(batch, s_art, in drop, in look);
                }
            });
        });

        allocated.Bytes.Should().Be(0L, allocated.ToString());
    }

    [Theory]
    [InlineData(1, false, 1)]
    [InlineData(2, false, 2)]
    [InlineData(9, false, 2)]
    [InlineData(10, false, 3)]
    [InlineData(250, false, 3)]
    [InlineData(10, true, 1)]
    public void A_stack_on_the_ground_shows_one_two_or_three(int amount, bool plain, int copies)
    {
        using GeometryCapture capture = new();
        RemoteEntityView drop = Drop(1, new Vector2(100f, 100f));

        int Vertices(int count) => capture.Draw(batch =>
        {
            batch.MinLineThickness = Pixel;
            RemoteEntityView stack = drop with { LootCount = count };
            LootDropRenderer.Draw(batch, s_art, in stack, new LootLook(ItemRarity.Common, LootPose.Lying, 1f, Plain: plain));
        }).Count;

        Vertices(amount).Should().Be(Vertices(1) * copies);
    }

    [Fact]
    public void The_name_stands_over_the_pieces_that_are_drawn()
    {
        RemoteEntityView one = Drop(1, new Vector2(100f, 100f)) with { LootCount = 1 };
        RemoteEntityView many = one with { LootCount = 10 };
        LootPose lying = LootPose.Lying;

        float Top(in RemoteEntityView drop, bool plain) => LootDropRenderer.IconTop(in drop, in lying, plain);

        Top(in many, plain: true).Should().Be(Top(in one, plain: true), "the low preset draws one piece");
        Top(in many, plain: false).Should().BeLessThan(Top(in one, plain: false));
    }

    [Theory]
    [InlineData(LootCurrency.Gold)]
    [InlineData(LootCurrency.Diamond)]
    public void A_pile_of_currency_is_no_heap(LootCurrency currency)
    {
        using GeometryCapture capture = new();
        RemoteEntityView pile = Drop(1, new Vector2(100f, 100f)) with { LootCurrency = currency };

        int Vertices(int count) => capture.Draw(batch =>
        {
            batch.MinLineThickness = Pixel;
            RemoteEntityView drop = pile with { LootCount = count };
            LootDropRenderer.Draw(batch, s_art, in drop, new LootLook(ItemRarity.Common, LootPose.Lying, 1f));
        }).Count;

        Vertices(500).Should().Be(Vertices(1));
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
            ActorStatusPainter.DrawBehind(batch, new Vector2(100f, 100f), 7f, 35f, SignLevels.Whole(effects), 1.3f, 5);
            ActorStatusPainter.Draw(batch, new Vector2(100f, 100f), 7f, 35f, SignLevels.Whole(effects), 1.3f, 5);
        });

        (Glyphs(ActorStatusPainter.Glyphs).Count / 4).Should().BeLessThanOrEqualTo(ActorStatusPainter.MaxQuads);
        foreach (ActorVisualEffectMask one in Enum.GetValues<ActorVisualEffectMask>().Where(m => m != 0 && (ActorStatusPainter.Glyphs & m) == m))
        {
            (Glyphs(one).Count / 4).Should().BeInRange(1, ActorStatusPainter.MaxQuads, one.ToString());
        }

        Glyphs(ActorVisualEffectMask.Slowed).Should().BeEmpty("an effect without a glyph draws none");
    }

    [Theory]
    [InlineData(AttackPhase.Travel, 0.5f, false)]
    [InlineData(AttackPhase.Travel, 0.9f, true)]
    [InlineData(AttackPhase.Windup, 1f, false)]
    public void DangerZone_TurnsItsRimWhiteOnlyInTheLastMomentBeforeTheHit(AttackPhase phase, float progress, bool warns)
    {
        AttackPhaseView spell = new(AttackKind.Spell, phase, progress, new Vector2(100f, 100f), Vector2.UnitX, 30f, 0f, AttackAreaShape.Circle, PhaseSeconds: 0.6f);

        IReadOnlyList<VertexColor> drawn = Zone(spell, default);

        drawn.Any(v => v.Color == GeometryCapture.Packed(new ColorRgba(255, 247, 214, 245))).Should().Be(warns);
    }

    [Theory]
    [InlineData(0f, false, 140)]
    [InlineData(0f, true, 49)]
    [InlineData(0.045f, false, 70)]
    [InlineData(0.09f, false, 0)]
    public void Strike_FlashesWhiteForNinetyMilliseconds_FaintWithReducedFlashes(float age, bool reduceFlashes, int alpha)
    {
        AttackPhaseView strike = new(AttackKind.Spell, AttackPhase.Recovery, 0f, new Vector2(100f, 100f), Vector2.UnitX, 30f, 0f, AttackAreaShape.Circle, PhaseSeconds: 0.3f, StrikeSeconds: age);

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

    // One spell with a one-tick strike, stepped as the client does: the packets carry the share of the whole attack.
    [Fact]
    public void Attack_WalkedFromWindupToStrike_FillsWithoutGoingBack_TurnsWhiteOnce_AndFlashesPastItsPhase()
    {
        const ushort TickRate = 20;
        const float Frame = 0.01f;
        RemoteEntityState state = FigureMoves.Figure(1UL, EntityKind.Monster, Vector2.Zero);
        List<float> reach = [];
        int whites = 0;
        bool white = false;
        float flashed = 0f;

        foreach ((AttackPhase phase, ushort ticks, float total) in new[]
        {
            (AttackPhase.Windup, (ushort)12, 0f), (AttackPhase.Travel, (ushort)8, 0.48f), (AttackPhase.Active, (ushort)1, 0.8f), (AttackPhase.Recovery, (ushort)4, 0.84f),
        })
        {
            using EntityAttackPhaseEvent pkt = new()
            {
                AttackKind = AttackKind.Spell,
                Phase = phase,
                PhaseDurationTicks = ticks,
                Progress = total,
                TargetX = 100f,
                TargetY = 100f,
                DirectionX = 1f,
                AreaRadius = 40f,
                Shape = AttackAreaShape.Circle,
            };
            state.ApplyAttackPhase(pkt, TickRate);
            for (float t = 0f; t < (ticks / (float)TickRate) - (Frame * 0.5f); t += Frame)
            {
                IReadOnlyList<VertexColor> drawn = Zone(state.Attack.View(), default, plain: true);
                bool isWhite = drawn.Any(v => v.Color == GeometryCapture.Packed(new ColorRgba(255, 247, 214, 245)));
                whites += isWhite && !white ? 1 : 0;
                white = isWhite;
                if (phase is AttackPhase.Windup or AttackPhase.Travel)
                {
                    reach.Add(FillReach(drawn));
                }
                else if (drawn.Count > 0)
                {
                    flashed += Frame;
                }

                state.Advance(Frame);
            }
        }

        reach.Zip(reach.Skip(1), (a, b) => b - a).Should().OnlyContain(step => step >= 0f && step < 3f);
        reach[^1].Should().BeApproximately(40f, 2f, "the fill meets the rim at the hit");
        whites.Should().Be(1);
        flashed.Should().BeApproximately(AttackTelegraphRenderer.StrikeFlashSeconds, Frame * 1.5f);
    }

    // How far from the centre the fill reaches: the plain preset draws it in the only colours that faint.
    private static float FillReach(IReadOnlyList<VertexColor> drawn) =>
        drawn.Where(v => v.Color >> 24 <= 90).Select(v => v.Position.X - 100f).DefaultIfEmpty(0f).Max();

    [Fact]
    public void LootThatComesIntoViewAfterATeleport_LiesStill()
    {
        LootDropTracker tracker = new();
        Vector2 there = new(5000f, 0f);
        tracker.Observe([], Vector2.Zero, 0f);
        tracker.Observe([], Vector2.Zero, 5f);

        tracker.Observe([Drop(1, there)], there, 5.1f);
        tracker.Observe([Drop(1, there), Drop(2, there)], there, 7f);

        tracker.Pose(1, 5.15f, reduceMotion: false).Should().Be(LootPose.Lying);
        tracker.Pose(2, 7.05f, reduceMotion: false).Landed.Should().BeFalse("loading is over again");
    }

    [Fact]
    public void ADropThatFoundTheTableFull_LiesStillWhenASlotFrees()
    {
        LootDropTracker tracker = new();
        List<RemoteEntityView> drops = [.. Enumerable.Range(1, LootDropTracker.Capacity).Select(i => Drop((ulong)i, new Vector2(1000f, i)))];
        drops.Add(Drop(999, new Vector2(20f, 0f)));
        tracker.Observe([], Vector2.Zero, 0f);
        tracker.Observe(drops, Vector2.Zero, 5f);

        drops.RemoveAt(0);
        tracker.Observe(drops, Vector2.Zero, 5.1f);
        tracker.Observe(drops, Vector2.Zero, 5.2f);

        tracker.Pose(999, 5.25f, reduceMotion: false).Should().Be(LootPose.Lying);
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
        ActorFooting footing = new(new Vector2(100f, 100f), 7f, 7f, 35f, 0f, false, null, default, null, default);
        HandRule hand = FlatGround.Plain(reach: 8).Hand;

        _ = capture.Draw(batch => markers.DrawVillager(batch, 1, in footing, Vector2.Zero, new Vector2(1000f, 0f), hand, 0.06f));
        markers.VillagerShown(1).Should().Be(0f);
        _ = capture.Draw(batch => markers.DrawVillager(batch, 1, in footing, Vector2.Zero, new Vector2(100f, 0f), hand, 0.06f));
        markers.VillagerShown(1).Should().BeApproximately(0.5f, 0.01f);
        _ = capture.Draw(batch => markers.DrawVillager(batch, 1, in footing, Vector2.Zero, new Vector2(100f, 0f), hand, 0.06f));
        markers.VillagerShown(1).Should().Be(1f);
    }

    [Fact]
    public void VillagerMarker_BehindAWall_IsNotShown()
    {
        using GeometryCapture capture = new();
        GroundMarkerRenderer markers = new();
        ActorFooting footing = new(new Vector2(100f, 100f), 7f, 7f, 35f, 0f, false, null, default, null, default);
        ChunkWorld2D world = FlatGround.Plain(reach: 8);
        world.Buildings.ForcePlaceStructure(1, 0, StructureKind.StoneWall);

        _ = capture.Draw(batch => markers.DrawVillager(
            batch, 1, in footing, new Vector2(16f, 16f), new Vector2(80f, 16f), world.Hand, 0.06f));

        markers.VillagerShown(1).Should().Be(0f);
    }

    [Theory]
    [InlineData(false, 0.1f)]
    [InlineData(true, 0f)]
    public void AStruckCharacter_WearsTheHit_UnlessItLiesOnTheGround(bool down, float expected) =>
        ActorMotion.WithHit(default, 0.1f, down).HitRemaining.Should().Be(expected);

    // Zones lie on the ground: the ground pass draws them before the y-sorted bodies, and no body draws its own.
    [Fact]
    public void DangerZones_AreDrawnBeforeEveryBody()
    {
        string world = Path.Combine(DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory), "desktop", "Carbon.Desktop.Rendering", "World");
        string scene = File.ReadAllText(Path.Combine(world, "..", "Composition", "WorldSceneRenderer.cs"));

        int ground = scene.IndexOf("_ground.DrawActors(", StringComparison.Ordinal);
        int bodies = scene.IndexOf("_standing.Draw(", StringComparison.Ordinal);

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
