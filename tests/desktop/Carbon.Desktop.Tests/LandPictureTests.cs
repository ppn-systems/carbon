// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The land shown ahead is the land the generator makes for the same text.</summary>
public sealed class LandPictureTests
{
    [Theory]
    [InlineData("1337")]
    [InlineData("my home")]
    [InlineData("-42")]
    public void Survey_OfATypedSeed_HasTheGeneratorsOwnBiomes(string text)
    {
        ulong seed = WorldSeed.Resolve(text);
        WorldGenerationConfig settings = LandBelow.Settings(WorldTemplateCatalog.LoadEmbedded(), seed)!;

        LandSurvey survey = LandSurveyor.Survey(settings, CancellationToken.None, side: 32, tilesPerCell: 25);

        ProceduralWorldGenerator generator = new(seed);
        int compared = 0;
        for (int row = 0; row < survey.Side; row++)
        {
            for (int column = 0; column < survey.Side; column++)
            {
                (int x, int y) = survey.WorldTileOf(column, row);
                MapTile made = generator.SampleTile(x, y);
                // Rivers, their banks and the springs of the desert are not on the picture.
                if (generator.GetRiverDistance(x, y) <= WorldConstants.RiparianReach || survey.TileAt(column, row).Biome == BiomeKind.DuneDesert)
                {
                    continue;
                }

                compared++;
                Water(survey.TileAt(column, row).Biome).Should().Be(Water(made.Biome), "{0},{1}", x, y);
                if (!Water(made.Biome))
                {
                    survey.TileAt(column, row).Biome.Should().Be(made.Biome, "{0},{1}", x, y);
                }
            }
        }

        compared.Should().BeGreaterThan(survey.Side * survey.Side / 3);
        survey.Landing.Should().Be(generator.SpawnTile);
        survey.WorldTileOf(survey.Side / 2, survey.Side / 2).Should().Be(generator.SpawnTile, "the mark is in the middle");
    }

    [Fact]
    public void Survey_GivenUp_Throws()
    {
        using CancellationTokenSource given = new();
        given.Cancel();

        Action survey = () => LandSurveyor.Survey(new WorldGenerationConfig(1UL), given.Token, side: 8);

        survey.Should().Throw<OperationCanceledException>();
    }

    [Fact]
    public void WidestLands_AreOrderedByWhatTheyCoverAndLeaveWaterOut()
    {
        LandSurvey survey = LandSurveyor.Survey(new WorldGenerationConfig(1337UL), CancellationToken.None, side: 48, tilesPerCell: 60);

        BiomeKind[] widest = survey.WidestLands(3);

        int Cells(BiomeKind biome)
        {
            int cells = 0;
            for (int i = 0; i < survey.Side * survey.Side; i++)
            {
                cells += survey.TileAt(i % survey.Side, i / survey.Side).Biome == biome ? 1 : 0;
            }

            return cells;
        }

        widest.Should().HaveCount(3).And.OnlyHaveUniqueItems().And.NotContain([BiomeKind.ShallowWater, BiomeKind.DeepOcean]);
        Cells(widest[0]).Should().BeGreaterThanOrEqualTo(Cells(widest[1]));
        Cells(widest[1]).Should().BeGreaterThanOrEqualTo(Cells(widest[2]));
        foreach (BiomeKind other in Enum.GetValues<BiomeKind>())
        {
            if (!Water(other) && Array.IndexOf(widest, other) < 0)
            {
                Cells(other).Should().BeLessThanOrEqualTo(Cells(widest[2]));
            }
        }
    }

    [Fact]
    public void Draw_WithNoLandToShow_GivesNothing()
    {
        LandPictureArtist artist = new(Substitute.For<ILandSettings>(), static () => null);

        artist.Draw(5UL, CancellationToken.None).Should().BeNull();
    }

    [Fact]
    public void Draw_PaintsEveryCellOfTheSurveyOpaque()
    {
        ILandSettings land = Substitute.For<ILandSettings>();
        land.Below(9UL).Returns(new WorldGenerationConfig(9UL));
        LandPictureArtist artist = new(land, static () => null);

        LandPicture picture = artist.Draw(9UL, CancellationToken.None)!;

        picture.Side.Should().Be(LandSurveyor.DefaultSide);
        picture.Pixels.Should().HaveCount(picture.Side * picture.Side * 4);
        picture.Pixels[3].Should().Be(255);
        picture.Widest.Should().NotBeEmpty();
    }

    private static bool Water(BiomeKind biome) => biome is BiomeKind.ShallowWater or BiomeKind.DeepOcean;
}
