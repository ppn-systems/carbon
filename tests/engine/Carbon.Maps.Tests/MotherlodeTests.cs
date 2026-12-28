// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The motherlode as the maps have it: where it stands, its stages, its crew and its return (ADR-194).</summary>
public sealed class MotherlodeTests
{
    private const ulong Seed = 1337UL;

    [Theory]
    [InlineData(100f, 0)]
    [InlineData(76f, 0)]
    [InlineData(75f, 1)]
    [InlineData(50f, 2)]
    [InlineData(25f, 3)]
    [InlineData(1f, 3)]
    [InlineData(0f, 4)]
    public void Broken_IsReadFromWhatIsLeft(float left, int stages) => MotherlodeStages.Broken(left, 100f).Should().Be(stages);

    [Fact]
    public void WakesPack_IsTheSecondAndTheThirdStage() =>
        Enumerable.Range(1, MotherlodeStages.Count).Where(MotherlodeStages.WakesPack).Should().Equal(2, 3);

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(1, 2, 1)]
    [InlineData(0, 3, 2)]
    [InlineData(3, 4, 0)]
    public void PacksBetween_CountsTheWakingStagesOfASpan(int was, int now, int packs) =>
        MotherlodePackRules.PacksBetween(was, now).Should().Be(packs);

    [Fact]
    public void Crew_CountsEachStrikerOnce_AndTheNextStageStartsWithNobody()
    {
        MotherlodeCrews crews = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        crews.Join((1, 2), first);
        crews.Join((1, 2), first);
        crews.Join((1, 2), second);
        List<Guid> paid = [];

        crews.Take((1, 2), paid);

        paid.Should().Equal(first, second);
        List<Guid> next = [];
        crews.Take((1, 2), next);
        next.Should().BeEmpty();
    }

    [Fact]
    public void TwoGeneratorsOfOneSeed_PlaceTheSameLodes()
    {
        List<MotherlodeSite> first = Sites(new CavernWorldGenerator(Seed));
        List<MotherlodeSite> second = Sites(new CavernWorldGenerator(Seed));

        second.Select(s => (s.TileX, s.TileY, s.Ore)).Should().Equal(first.Select(s => (s.TileX, s.TileY, s.Ore)));
        second.SelectMany(s => s.Mouths.ToArray()).Should().Equal(first.SelectMany(s => s.Mouths.ToArray()));
    }

    [Fact]
    public void SomeMinesHaveALode_AndSomeHaveNone()
    {
        CavernWorldGenerator generator = new(Seed);
        int mines = 0;
        for (int cy = -8; cy <= 8; cy++)
        {
            for (int cx = -8; cx <= 8; cx++)
            {
                mines += generator.Caves.GetCell(cx, cy).Exists ? 1 : 0;
            }
        }

        Sites(generator).Count.Should().BeInRange(mines / 8, mines / 2);
    }

    [Fact]
    public void EveryLode_StandsWithItsSeamInTheRock_AndItsMouthsFarOnTheFloor()
    {
        CavernWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator);

        foreach (MotherlodeSite site in Sites(generator).Take(12))
        {
            world.Props.TryGetPropAt(site.TileX, site.TileY, out MapProp prop).Should().BeTrue();
            prop.Type.Should().Be(MapPropKind.Motherlode);
            site.Seam.ToArray().Should().NotBeEmpty().And.OnlyContain(t => generator.SampleTile(t.X, t.Y).IsSolid);
            site.Mouths.ToArray().Should().NotBeEmpty().And.OnlyContain(m =>
                !generator.SampleTile(m.X, m.Y).IsSolid &&
                ((m.X - site.TileX) * (m.X - site.TileX)) + ((m.Y - site.TileY) * (m.Y - site.TileY)) >= 12 * 12);
        }
    }

    [Fact]
    public void ARestore_WaitsForItsTimeAndForNobodyToLook_AlsoAfterARestart()
    {
        CavernWorldGenerator generator = new(Seed);
        MotherlodeSite site = Sites(generator)[0];
        ChunkWorld2D before = new(generator);
        before.PropEdits.Strikes.TryDamagePropAt(site.TileX, site.TileY, float.MaxValue, byte.MaxValue, respawnAtTick: 0UL, out _)
            .Should().BeTrue();
        before.PropEdits.Restoring.Schedule(site.TileX, site.TileY, atUnixMs: 1000L);
        before.TryGetDelta(Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY), out ChunkDelta? saved).Should().BeTrue();
        byte[] row = saved!.Serialize(currentTick: 0UL);

        ChunkWorld2D after = new(new CavernWorldGenerator(Seed));
        after.ImportDelta(ChunkDelta.Deserialize(row, currentTick: 0UL, TestStructures.Shipped));
        List<(int TileX, int TileY, float Durability)> restored = [];

        after.PropEdits.Restoring.ProcessDue(999L, 20, Nothing, Nobody, restored).Should().Be(0, "it is not yet due");
        after.PropEdits.Restoring.ProcessDue(1000L, 20, Nothing, static (_, _, _) => true, restored).Should().Be(0, "someone looks");
        after.PropEdits.Restoring.ProcessDue(1000L, 20, Nothing, Nobody, restored).Should().Be(1);

        after.Props.TryGetPropAt(site.TileX, site.TileY, out MapProp back).Should().BeTrue();
        back.Destructibility.IsDestroyed.Should().BeFalse();
        back.Destructibility.CurrentDurability.Should().Be(back.Destructibility.MaxDurability);
    }

    private static bool Nothing(int x, int y) => false;

    private static bool Nobody(int x, int y, int within) => false;

    private static List<MotherlodeSite> Sites(CavernWorldGenerator generator)
    {
        List<MotherlodeSite> sites = [];
        for (int cy = -8; cy <= 8; cy++)
        {
            for (int cx = -8; cx <= 8; cx++)
            {
                if (generator.MotherlodeOf(cx, cy) is { } site)
                {
                    sites.Add(site);
                }
            }
        }

        return sites;
    }
}
