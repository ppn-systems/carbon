// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Maps.Farming;
using Carbon.Desktop.Rendering.World.Farming;
using Carbon.Maps.Farming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The pictures of the crops (prompt 187): one for every crop and stage, each told apart in solid black.</summary>
public sealed class CropArtTests
{
    // A plant drawn about eleven cells square with its outline (prompt 383); three of them stand on a plot.
    private const int MostBlocks = 48;
    private const int MostRows = 12;

    private static readonly CropKind[] s_crops = [.. Enum.GetValues<CropKind>().Where(crop => crop != CropKind.None)];

    [Fact]
    public void LookOf_EveryCropStageAndHalf_HasAPictureWithinTheBlockBudget()
    {
        foreach (CropKind crop in s_crops)
        {
            for (int stage = 0; stage <= FarmingRules.RipeStage; stage++)
            {
                foreach (float share in new[] { 0f, 0.5f })
                {
                    CropLook look = CropArt.LookOf(crop, stage, share);

                    look.Picture.Blocks.Length.Should().BeInRange(1, MostBlocks, "{0} at stage {1}", crop, stage);
                }
            }
        }
    }

    [Fact]
    public void LookOf_EveryPlant_IsAtMostTwelveCellsHigh()
    {
        foreach (CropKind crop in s_crops)
        {
            for (int stage = 0; stage <= FarmingRules.RipeStage; stage++)
            {
                foreach (float share in new[] { 0f, 0.5f })
                {
                    CropLook look = CropArt.LookOf(crop, stage, share);

                    (Bottom(look) - Top(look)).Should().BeLessThanOrEqualTo(MostRows, "{0} at stage {1}", crop, stage);
                }
            }
        }
    }

    [Fact]
    public void LookOf_Stage0_ShowsOneShapeOfMoundWithASeedOfItsOwnThenASprout()
    {
        CropLook wheat = CropArt.LookOf(CropKind.Wheat, 0, 0f);
        HashSet<string> seeds = [];

        foreach (CropKind crop in s_crops)
        {
            CropLook mound = CropArt.LookOf(crop, 0, 0.49f);

            Silhouette(mound).Should().Be(Silhouette(wheat), "{0} lies under the same heap of earth", crop);
            seeds.Add(string.Join(';', Posed(mound).Select(block => block.ToString()))).Should().BeTrue("{0} has its own seed", crop);
            CropArt.LookOf(crop, 0, 0.5f).Picture.Should().NotBeSameAs(mound.Picture);
        }
    }

    [Fact]
    public void LookOf_EveryCropAndStage_DiffersInSolidBlack()
    {
        Dictionary<string, string> shapes = [];
        foreach (CropKind crop in s_crops)
        {
            for (int stage = 0; stage <= FarmingRules.RipeStage; stage++)
            {
                // The second half of stage 0 is the sprout.
                string shape = Silhouette(CropArt.LookOf(crop, stage, stage == 0 ? 0.5f : 0f));

                shapes.Should().NotContainKey(shape, "{0} at stage {1} would look like another in solid black", crop, stage);
                shapes[shape] = $"{crop} {stage}";
            }
        }

        shapes.Should().HaveCount(s_crops.Length * (FarmingRules.RipeStage + 1));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    public void LookOf_SecondHalfOfAStage_IsTallerByItsRise(int stage, int rise)
    {
        foreach (CropKind crop in s_crops)
        {
            CropLook early = CropArt.LookOf(crop, stage, 0.49f);
            CropLook late = CropArt.LookOf(crop, stage, 0.5f);

            Top(late).Should().Be(Top(early) - rise, "{0} grows", crop);
            Bottom(late).Should().Be(Bottom(early), "{0} stays on the ground", crop);
        }
    }

    [Fact]
    public void LookOf_Ripe_NeverGrowsTaller() =>
        s_crops.Should().OnlyContain(crop => !CropArt.LookOf(crop, FarmingRules.RipeStage, 0.9f).Taller);

    [Fact]
    public void LookOf_NoCrop_Throws() =>
        ((Action)(() => CropArt.LookOf(CropKind.None, 1, 0f))).Should().Throw<ArgumentOutOfRangeException>();

    private static IEnumerable<CropBlock> Posed(CropLook look) =>
        look.Picture.Blocks.ToArray().Select(block => look.Picture.Posed(in block, 0, look.Taller));

    private static int Top(CropLook look) => Posed(look).Min(block => block.Row);

    private static int Bottom(CropLook look) => Posed(look).Max(block => block.Row + block.Rows);

    private static string Silhouette(CropLook look)
    {
        SortedSet<(int, int)> cells = [];
        foreach (CropBlock block in Posed(look))
        {
            for (int row = block.Row; row < block.Row + block.Rows; row++)
            {
                for (int column = block.Column; column < block.Column + block.Columns; column++)
                {
                    _ = cells.Add((row, column));
                }
            }
        }

        return string.Join(';', cells);
    }
}
