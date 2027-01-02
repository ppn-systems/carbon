// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Settlements;
using Carbon.Maps.Underworld;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// The plans of the ruins of the underworld: nothing is hidden behind a tall piece, every plan says where its floor runs
/// from and to, the keeper's court is clear, and a way through a great temple leaves a gate.
/// </summary>
public sealed class UnderworldRuinPlanTests
{
    private static readonly PlaceKind[] s_kinds =
        [PlaceKind.LeftHome, PlaceKind.MinersCamp, PlaceKind.RootTemple, PlaceKind.GreatTemple];

    [Fact]
    public void Layouts_OfEveryKind_AreAsManyAsDrawn() => s_kinds.Select(RuinLayouts.CountOf).Should().Equal(3, 3, 3, 2);

    [Fact]
    public void Layouts_NeverStandAnythingWhereATallPieceHidesIt()
    {
        foreach ((string name, RuinPiece[] pieces) in Layouts())
        {
            AssertNothingHidden(name, [.. pieces.Select(p => (p.X, p.Y, p.Kind))]);
        }
    }

    [Fact]
    public void Layouts_HoldAChestAndAStone_AndNothingOfAPlayersHome()
    {
        foreach ((string name, RuinPiece[] pieces) in Layouts())
        {
            pieces.Should().Contain(p => p.Kind == StructureKind.OldChest || p.Kind == StructureKind.MinerCache, name);
            pieces.Should().Contain(p => p.Kind == StructureKind.RunedStone, name);
            pieces.Should().NotContain(
                p => p.Kind == StructureKind.StandingTorch || p.Kind == StructureKind.RugSmall || p.Kind == StructureKind.Chair ||
                    p.Kind == StructureKind.FlowerVase || p.Kind == StructureKind.RoofPillar, name);
        }
    }

    [Fact]
    public void Layouts_AreEachAShapeOfTheirOwn()
    {
        List<string> shapes = [];
        foreach (PlaceKind kind in s_kinds)
        {
            for (byte variant = 0; variant < RuinLayouts.CountOf(kind); variant++)
            {
                RuinLayout layout = RuinLayouts.Of(kind, variant);
                shapes.Add(Shape(layout.Pieces(false)));
                shapes.Add(Shape(layout.Pieces(true)));
            }
        }

        // The octagon and the colonnade are their own mirrors in outline; no two layouts are each other's.
        shapes.Where((_, i) => i % 2 == 0).Should().OnlyHaveUniqueItems();
        for (int i = 0; i < shapes.Count; i += 2)
        {
            shapes.Where((_, j) => j / 2 != i / 2).Should().NotContain(shapes[i]);
        }
    }

    [Fact]
    public void Layouts_Mirrored_KeepEveryWidePieceWholeAndAnchoredAtItsWestEnd()
    {
        foreach ((string name, RuinPiece[] pieces) in Layouts())
        {
            foreach (RuinPiece anchor in pieces.Where(p => p.Part == 0 && RuinLayout.WidthOf(p.Kind) > 1))
            {
                for (int part = 1; part < RuinLayout.WidthOf(anchor.Kind); part++)
                {
                    pieces.Should().Contain(new RuinPiece(anchor.X + part, anchor.Y, anchor.Kind, part), name);
                }
            }

            pieces.Count(p => RuinLayout.WidthOf(p.Kind) > 1).Should().Be(
                3 * pieces.Count(p => p.Part == 0 && RuinLayout.WidthOf(p.Kind) > 1), name);
        }
    }

    [Fact]
    public void SmallLayouts_RunTheirFloorFromAnOpeningOnTheEdgeToTheirFire()
    {
        foreach (PlaceKind kind in s_kinds.Where(k => k != PlaceKind.GreatTemple))
        {
            for (byte variant = 0; variant < RuinLayouts.CountOf(kind); variant++)
            {
                RuinLayout layout = RuinLayouts.Of(kind, variant);
                foreach (bool mirrored in new[] { false, true })
                {
                    string name = $"{kind} {variant} mirrored {mirrored}";
                    int east = mirrored ? -1 : 1;
                    (int X, int Y) focus = (east * layout.Focus.X, layout.Focus.Y);
                    (int X, int Y) opening = (east * layout.Opening.X, layout.Opening.Y);
                    RuinPiece[] pieces = layout.Pieces(mirrored).ToArray();

                    StructureKind fire = kind == PlaceKind.LeftHome ? StructureKind.HomeHearth
                        : kind == PlaceKind.MinersCamp ? StructureKind.Campfire : StructureKind.EmberBowl;
                    pieces.Should().Contain(p => p.X == focus.X && p.Y == focus.Y && p.Kind == fire && p.Part == RuinLayout.WidthOf(fire) / 2, name);
                    (Math.Abs(opening.X) == layout.HalfWidth || Math.Abs(opening.Y) == layout.HalfHeight).Should().BeTrue(name);
                    HashSet<(int, int)> closed = [.. pieces.Where(p => p.Kind != StructureKind.Rubble).Select(p => (p.X, p.Y))];
                    closed.Should().NotContain(opening, name);
                    Reaches(opening, focus, closed, layout.HalfWidth, layout.HalfHeight).Should().BeTrue(name);
                }
            }
        }
    }

    // Each building fell once, to one side, and its blocks lie there.
    [Fact]
    public void WalledLayouts_LieWhereTheyFell()
    {
        foreach (PlaceKind kind in s_kinds.Where(k => k != PlaceKind.MinersCamp))
        {
            for (byte variant = 0; variant < RuinLayouts.CountOf(kind); variant++)
            {
                RuinLayout layout = RuinLayouts.Of(kind, variant);
                (int east, int south) = layout.Fallen switch
                {
                    RuinSide.East => (1, 0),
                    RuinSide.West => (-1, 0),
                    RuinSide.South => (0, 1),
                    RuinSide.North => (0, -1),
                    _ => throw new ArgumentOutOfRangeException(nameof(variant)),
                };
                int[] along = [.. layout.Pieces(false).ToArray().Where(p => p.Kind == StructureKind.Rubble)
                    .Select(p => (east * p.X) + (south * p.Y))];
                along.Count(a => a > 0).Should().BeGreaterThan(2 * along.Count(a => a < 0), "{0} {1} fell to the {2}", kind, variant, layout.Fallen);
            }
        }
    }

    [Fact]
    public void GreatLayouts_LeaveTheCourtAndItsAxesToTheKeeper()
    {
        foreach ((string name, RuinPiece[] pieces) in Layouts(PlaceKind.GreatTemple))
        {
            pieces.Should().OnlyContain(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Y)) > 6, name);
            pieces.Should().NotContain(p => p.Kind == StructureKind.Campfire || p.Kind == StructureKind.EmberBowl, name);
            pieces.Should().NotContain(
                p => (p.X == 0 || p.Y == 0) && p.Kind != StructureKind.RuinedWall && p.Kind != StructureKind.Rubble, name);
            pieces.Count(p => p.Kind == StructureKind.OldChest).Should().Be(4, name);
            pieces.Count(p => p.Kind == StructureKind.RunedStone).Should().Be(4, name);
            pieces.Count(p => p.Kind == StructureKind.KneelingFigure).Should().Be(4, name);
            AssertNoSlot(name, [.. pieces.Where(p => p.Kind != StructureKind.Rubble).Select(p => (p.X, p.Y))]);
        }
    }

    [Fact]
    public void GreatLayouts_HaveWallsThatAreOneRingInOrder()
    {
        foreach (byte variant in new byte[] { 0, 1 })
        {
            foreach (bool mirrored in new[] { false, true })
            {
                RuinLayout layout = RuinLayouts.Of(PlaceKind.GreatTemple, variant);
                RuinPiece[] ring = GreatTempleGates.Ring(variant, mirrored).ToArray();
                HashSet<(int, int)> walls = [.. ring.Select(p => (p.X, p.Y))];
                ring.Length.Should().Be(layout.Pieces(mirrored).ToArray().Count(p => p.Kind == StructureKind.RuinedWall));
                for (int i = 0; i < ring.Length; i++)
                {
                    RuinPiece next = ring[(i + 1) % ring.Length];
                    (Math.Abs(next.X - ring[i].X) + Math.Abs(next.Y - ring[i].Y)).Should().Be(
                        1, "{0} and {1} follow each other in the ring", ring[i], next);
                }
            }
        }
    }

    // The ways of any cell without a mine are those a lair could have, and far cheaper to ask than the lairs themselves.
    [Theory]
    [InlineData(1337UL)]
    [InlineData(4242UL)]
    public void GreatTemple_OverAThousandHubs_KeepsAChestAndAStoneAndShowsNoFault(ulong seed)
    {
        UnderworldRig rig = new(seed);
        GreatTempleSites temples = rig.Ground.GreatTemples;
        List<VillagePlacement> pieces = [];
        HashSet<bool> mirrored = [];
        int sites = 0;
        for (int y = -25; y < 25; y++)
        {
            for (int x = -25; x < 25; x++)
            {
                UnderworldCell cell = rig.Cells.GetCell(x, y);
                if (cell.HasAscent)
                {
                    continue;
                }

                PlaceSite site = new(true, cell.HubX, cell.HubY, (byte)(sites++ & 1));
                pieces.Clear();
                temples.Expand(in site, pieces);
                RuinPlan plan = temples.PlanOf(in site);
                _ = mirrored.Add(plan.Mirrored);
                string name = $"the great temple at {site.TileX},{site.TileY}";
                pieces.Should().Contain(p => p.Type == StructureKind.OldChest, name);
                pieces.Should().Contain(p => p.Type == StructureKind.RunedStone, name);
                pieces.Count(p => p.Type == StructureKind.OldChest).Should().BeLessThanOrEqualTo(2, name);
                pieces.Count(p => p.Type == StructureKind.RunedStone).Should().BeLessThanOrEqualTo(2, name);
                pieces.Count(p => p.Type == StructureKind.GatePillar).Should().BeInRange(1, 2 * cell.Ways.Length, name);
                List<(int X, int Y, StructureKind Kind)> local = [.. pieces.Select(p => (p.X - site.TileX, p.Y - site.TileY, p.Type))];
                AssertNothingHidden(name, local);
                HashSet<(int, int)> solid = [.. local.Where(p => p.Kind != StructureKind.Rubble).Select(p => (p.X, p.Y))];
                AssertNoSlot(name, solid);

                // The plan's opening is a gate: a tile of the ring where nothing stands.
                (int X, int Y) opening = (plan.OpeningX - site.TileX, plan.OpeningY - site.TileY);
                solid.Should().NotContain(opening, name);
                GreatTempleGates.Ring(site.Variant, plan.Mirrored).ToArray()
                    .Should().Contain(p => p.X == opening.X && p.Y == opening.Y, name);
                (plan.FocusX, plan.FocusY).Should().Be((site.TileX, site.TileY), name);
            }
        }

        sites.Should().BeGreaterThan(1000);
        mirrored.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(1337UL)]
    [InlineData(4242UL)]
    public void SmallRuins_OverAThousandSites_KeepAChestOrCacheAndAStone(ulong seed)
    {
        UnderworldRig rig = new(seed);
        List<VillagePlacement> pieces = [];
        HashSet<bool> mirrored = [];
        int sites = 0;
        foreach (UnderworldRuinSites kind in rig.Ground.Ruins.OfType<UnderworldRuinSites>())
        {
            for (int y = -22; y < 22; y++)
            {
                for (int x = -22; x < 22; x++)
                {
                    PlaceSite site = kind.GetCell(x, y);
                    if (!site.Exists)
                    {
                        continue;
                    }

                    sites++;
                    pieces.Clear();
                    kind.Expand(in site, pieces);
                    RuinPlan plan = kind.PlanOf(in site);
                    _ = mirrored.Add(plan.Mirrored);
                    pieces.Should().Contain(p => p.Type == StructureKind.OldChest || p.Type == StructureKind.MinerCache);
                    pieces.Should().Contain(p => p.Type == StructureKind.RunedStone);
                    pieces.Should().HaveCount(RuinLayouts.Of(kind.Kind, site.Variant).Pieces(plan.Mirrored).Length, "none is cut");
                }
            }
        }

        sites.Should().BeGreaterThan(1000);
        mirrored.Should().HaveCount(2);
    }

    // As a client and a server would ask, each in an order of its own.
    [Theory]
    [InlineData(1337UL)]
    [InlineData(987654321UL)]
    public void Ruins_AskedInAnyOrder_AreTheSame(ulong seed)
    {
        static List<string> Ask(ulong seed, bool backwards)
        {
            UnderworldRig rig = new(seed);
            UnderworldYardSites[] kinds = rig.Ground.Ruins;
            List<(int Kind, int X, int Y)> asked = [];
            for (int kind = 0; kind < kinds.Length; kind++)
            {
                for (int y = -2; y < 2; y++)
                {
                    for (int x = -2; x < 2; x++)
                    {
                        asked.Add((kind, x, y));
                    }
                }
            }

            if (backwards)
            {
                asked.Reverse();
            }

            List<string> answers = [];
            foreach ((int kind, int x, int y) in asked)
            {
                PlaceSite site = kinds[kind].GetCell(x, y);
                if (!site.Exists)
                {
                    continue;
                }

                List<VillagePlacement> pieces = [];
                kinds[kind].Expand(in site, pieces);
                answers.Add($"{kind} {x} {y} {site} {kinds[kind].PlanOf(in site)} {string.Join(';', pieces)}");
            }

            answers.Sort(StringComparer.Ordinal);
            return answers;
        }

        List<string> forward = Ask(seed, backwards: false);
        forward.Should().NotBeEmpty();
        Ask(seed, backwards: true).Should().Equal(forward);
    }

    private static IEnumerable<(string Name, RuinPiece[] Pieces)> Layouts(params PlaceKind[] kinds)
    {
        foreach (PlaceKind kind in kinds.Length > 0 ? kinds : s_kinds)
        {
            for (byte variant = 0; variant < RuinLayouts.CountOf(kind); variant++)
            {
                RuinLayout layout = RuinLayouts.Of(kind, variant);
                yield return ($"{kind} {variant}", layout.Pieces(false).ToArray());
                yield return ($"{kind} {variant} mirrored", layout.Pieces(true).ToArray());
            }
        }
    }

    // The walls of a ruin, which are most of its outline.
    private static string Shape(ReadOnlySpan<RuinPiece> pieces) => string.Join(
        ';', pieces.ToArray().Where(p => p.Kind != StructureKind.Rubble).Select(p => $"{p.X},{p.Y}"));

    private static bool IsTall(StructureKind kind) => kind is StructureKind.HomeHearth or StructureKind.RootColumn or
        StructureKind.EmberBowl or StructureKind.GatePillar or StructureKind.KneelingFigure or StructureKind.MinersShelter;

    // A gate pillar may have wall south of it: the ways say where it stands.
    private static void AssertNothingHidden(string name, List<(int X, int Y, StructureKind Kind)> pieces)
    {
        foreach ((int x, int y, StructureKind kind) in pieces.Where(p => IsTall(p.Kind)))
        {
            if (kind != StructureKind.GatePillar)
            {
                pieces.Should().NotContain((x, y + 1, StructureKind.RuinedWall), "{0}: a wall under the {1} at {2},{3}", name, kind, x, y);
            }

            pieces.Should().NotContain(
                p => p.X == x && (p.Y == y - 1 || p.Y == y - 2) && (p.Kind == StructureKind.OldChest ||
                    p.Kind == StructureKind.MinerCache || p.Kind == StructureKind.RunedStone || p.Kind == StructureKind.Campfire),
                "{0}: the {1} at {2},{3} would hide it", name, kind, x, y);
        }
    }

    private static void AssertNoSlot(string name, HashSet<(int X, int Y)> solid)
    {
        foreach ((int x, int y) in solid)
        {
            foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(1, 0), (0, 1)])
            {
                bool slot = !solid.Contains((x + dx, y + dy)) && solid.Contains((x + (2 * dx), y + (2 * dy)));
                slot.Should().BeFalse("{0}: a gap of one tile lies beside {1},{2}", name, x, y);
            }
        }
    }

    private static bool Reaches((int X, int Y) from, (int X, int Y) to, HashSet<(int, int)> closed, int halfX, int halfY)
    {
        Queue<(int X, int Y)> open = new([from]);
        HashSet<(int, int)> seen = [from];
        while (open.TryDequeue(out (int X, int Y) at))
        {
            if (Math.Abs(at.X - to.X) + Math.Abs(at.Y - to.Y) == 1)
            {
                return true;
            }

            foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
            {
                (int X, int Y) next = (at.X + dx, at.Y + dy);
                if (Math.Abs(next.X) <= halfX && Math.Abs(next.Y) <= halfY && !closed.Contains(next) && seen.Add(next))
                {
                    open.Enqueue(next);
                }
            }
        }

        return false;
    }
}
