// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.War;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The guild war battlefield (ADR-097 D3): four equal arenas, mirrored, with three flags.</summary>
public sealed class WarfieldTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Arena_IsMirroredWestToEast_AndBothCampsAreAsFarFromEveryFlag(int arena)
    {
        (int ox, int oy) = WarfieldLayout.GetOrigin(arena);
        for (int y = 0; y < WarfieldLayout.Height; y++)
        {
            for (int x = 0; x < WarfieldLayout.Width; x++)
            {
                WarfieldLayout.IsFloor(ox + x, oy + y).Should().Be(WarfieldLayout.IsFloor(ox + WarfieldLayout.Width - 1 - x, oy + y));
            }
        }

        for (int flag = 0; flag < WarfieldLayout.FlagCount; flag++)
        {
            int west = Steps(WarfieldLayout.GetCampTile(arena, 0), WarfieldLayout.GetFlagTile(arena, flag));
            int east = Steps(WarfieldLayout.GetCampTile(arena, 1), WarfieldLayout.GetFlagTile(arena, flag));
            west.Should().BePositive("the flag is reachable on foot").And.Be(east);
        }
    }

    [Fact]
    public void Arenas_AreSeparatedByVoid_AndTheGeneratorDrawsTheLayout()
    {
        IWorldGenerator generator = WorldGeneratorFactory.Create(WorldGeneratorKinds.Warfield, 7UL, 0.01f, 32f, StructureCatalog.LoadEmbedded());

        for (int y = -2; y < 2 * WarfieldLayout.Spacing; y += 3)
        {
            for (int x = -2; x < 2 * WarfieldLayout.Spacing; x += 3)
            {
                generator.SampleTile(x, y).IsSolid.Should().Be(!WarfieldLayout.IsFloor(x, y), $"tile {x},{y}");
            }
        }

        (WarfieldLayout.Spacing - WarfieldLayout.Width).Should().BeGreaterThan(40, "one arena is not seen from another");
        WarfieldLayout.IsFloor(WarfieldLayout.Width, 10).Should().BeFalse();
    }

    private static int Steps((int X, int Y) from, (int X, int Y) to)
    {
        Dictionary<(int X, int Y), int> seen = new() { [from] = 0 };
        Queue<(int X, int Y)> queue = new([from]);
        while (queue.TryDequeue(out (int X, int Y) at))
        {
            if (at == to)
            {
                return seen[at];
            }

            foreach ((int X, int Y) next in new[] { (at.X + 1, at.Y), (at.X - 1, at.Y), (at.X, at.Y + 1), (at.X, at.Y - 1) })
            {
                if (WarfieldLayout.IsFloor(next.X, next.Y) && seen.TryAdd(next, seen[at] + 1))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return -1;
    }

    [Fact]
    public void Centres_AreTheMiddleOfTheirTiles()
    {
        (int x, int y) = WarfieldLayout.GetCampTile(2, 1);
        WarfieldLayout.GetCampCentre(2, 1, 32f).Should().Be(new System.Numerics.Vector2((x + 0.5f) * 32f, (y + 0.5f) * 32f));
        (x, y) = WarfieldLayout.GetFlagTile(3, 2);
        WarfieldLayout.GetFlagCentre(3, 2, 16f).Should().Be(new System.Numerics.Vector2((x + 0.5f) * 16f, (y + 0.5f) * 16f));
    }
}
