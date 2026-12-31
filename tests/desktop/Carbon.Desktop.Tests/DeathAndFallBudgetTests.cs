// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Atmospherics.Biomes;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Desktop.Tests;

/// <summary>What the worst frame of a fight and a felling costs (prompt 185).</summary>
public sealed class DeathAndFallBudgetTests(ITestOutputHelper output)
{
    private const int Deaths = 32;
    private const int Falls = 8;
    private const int Chips = 64;
    private const int MoreVertices = 2600;

    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory()!);

    [Fact]
    public void ThirtyTwoDeathsEightFallsAndSixtyFourChips_StayInTheBudgetAndAllocateNothing()
    {
        SubstituteWorldSession session = World();
        for (int i = 0; i < Deaths; i++)
        {
            MonsterRank rank = i % 8 == 0 ? MonsterRank.Boss : MonsterRank.Normal;
            RemoteEntityView monster = new((ulong)(i + 1), EntityKind.Monster, "wolf", new Vector2(40f * i, 100f), Vector2.Zero, 9f, 0f, 40f, ArchetypeId: 103, Rank: rank);

            // Where each gives off the most: an ordinary body as it breaks, a boss as it crumbles.
            session.Dying.Add(new DyingMonsterView(monster, rank == MonsterRank.Boss ? 2.2f : 0.55f));
        }

        DyingMonsterPresenter dying = new(s_art, new FigureAnimator(), new JumpDustVfx());
        IWorldReadModel world = session;
        int count = dying.Collect(world, world.Figures(), world, new ImpactPresenter(), new DrawMoment(default, 1f));
        DebrisParticleEmitter debris = new();
        using HeadlessGeometry geometry = new(1.5f);

        MapProp[] trees = new MapProp[Falls];
        for (int i = 0; i < Falls; i++)
        {
            PropSite site = new((i, 0), new Vector2(32f * i, 64f));
            trees[i] = MapProp.Create(MapPropKind.OakTree, in site, 14f, isSolid: true, default) with { GrowthStage = TreeGrowthStage.Mature };
        }

        // The same trees standing, each with the shade its crown casts: a falling one has none.
        foreach (MapProp tree in trees)
        {
            CanopyShade.Draw(geometry.Batch, in tree);
            VectorPropRenderer.DrawGround(geometry.Batch, in tree, s_art);
            VectorPropRenderer.DrawCanopy(geometry.Batch, in tree, s_art, 255);
        }

        int standing = geometry.VertexCount;

        // Going over, each leaving its stump behind.
        void Felling()
        {
            foreach (MapProp tree in trees)
            {
                MapProp stump = tree with { GrowthStage = TreeGrowthStage.Stump };
                VectorPropRenderer.DrawGround(geometry.Batch, in stump, s_art);
                VectorPropRenderer.DrawFalling(geometry.Batch, in tree, s_art, 0.7f, 1f, 255, 0.5f);
            }
        }

        geometry.Clear();
        Felling();
        int felled = geometry.VertexCount;
        geometry.Clear();
        debris.SpawnCells(new Vector2(0f, 100f), Chips, new ColorRgba(200, 160, 90, 255), new ColorRgba(90, 60, 40, 255), 0f, 7u);
        debris.Draw(geometry.Batch);
        int chips = geometry.VertexCount;

        void Frame()
        {
            geometry.Clear();
            for (int i = 0; i < count; i++)
            {
                dying.Draw(geometry.Batch, session, i, isNight: false, plain: false, animTime: 1f);
            }

            geometry.Clear();
            Felling();
            debris.Draw(geometry.Batch);
        }

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 600, _ => Frame());

        count.Should().Be(Deaths);
        debris.LiveParticleCount.Should().BeGreaterThanOrEqualTo(Chips);
        window.Bytes.Should().Be(0L, window.ToString());
        int cells = dying.CellsDrawn;
        output.WriteLine($"standing {standing} felled {felled} chips {chips} cells {cells}");
        cells.Should().BeInRange(1, DeathCellPainter.FrameBudget);
        (felled - standing + chips + (cells * 4)).Should().BeLessThanOrEqualTo(MoreVertices);
    }

    private static SubstituteWorldSession World()
    {
        SubstituteWorldSession session = new();
        session.Inner.ChunkWorld.Returns(new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)));
        session.Inner.LocalPlayerInterpolatedPosition.Returns(Vector2.Zero);
        return session;
    }
}
