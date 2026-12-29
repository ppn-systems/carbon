// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Desktop.Menu.Browsing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The small pictures of the lands of the listed worlds.</summary>
public sealed class LandThumbnailTests
{
    [Fact]
    public async Task Of_DrawsEachSeedOnce_AndAnswersWithItsOwnLand()
    {
        List<ulong> drawn = [];
        using LandThumbnails thumbnails = new((seed, _) =>
        {
            lock (drawn)
            {
                drawn.Add(seed);
            }

            return Plain((byte)seed);
        });

        thumbnails.Of(7UL).Should().BeNull("it is drawn away from the caller");
        await thumbnails.Running.ConfigureAwait(true);
        thumbnails.Of(9UL).Should().BeNull();
        await thumbnails.Running.ConfigureAwait(true);

        thumbnails.Of(7UL)!.Take(4).Should().Equal(7, 7, 7, 255);
        thumbnails.Of(9UL)!.Take(4).Should().Equal(9, 9, 9, 255);
        thumbnails.IsIdle.Should().BeTrue();
        drawn.Should().Equal(7UL, 9UL);
    }

    [Fact]
    public async Task Of_WithNoLand_StaysEmptyAndIsNotAskedAgain()
    {
        int asked = 0;
        using LandThumbnails thumbnails = new((_, _) =>
        {
            asked++;
            return null;
        });

        _ = thumbnails.Of(7UL);
        await thumbnails.Running.ConfigureAwait(true);

        thumbnails.Of(7UL).Should().BeNull();
        await thumbnails.Running.ConfigureAwait(true);
        asked.Should().Be(1);
    }

    [Fact]
    public async Task Dispose_ForgetsThePictures()
    {
        int asked = 0;
        using LandThumbnails thumbnails = new((seed, _) =>
        {
            asked++;
            return Plain((byte)seed);
        });
        _ = thumbnails.Of(7UL);
        await thumbnails.Running.ConfigureAwait(true);

        thumbnails.Dispose();

        thumbnails.Of(7UL).Should().BeNull();
        await thumbnails.Running.ConfigureAwait(true);
        asked.Should().Be(2);
    }

    [Fact]
    public void Shrink_AveragesTheLandEachPixelCovers()
    {
        int side = LandThumbnails.Side * 2;
        byte[] source = new byte[side * side * 4];
        for (int i = 0; i < side * side; i++)
        {
            byte value = (byte)(i % 2 == 0 ? 100 : 200);
            source[i * 4] = value;
            source[(i * 4) + 3] = 255;
        }

        byte[] small = LandShrink.ToSide(source, side, LandThumbnails.Side);

        small.Should().HaveCount(LandThumbnails.Side * LandThumbnails.Side * 4);
        small.Take(4).Should().Equal(150, 0, 0, 255);
    }

    private static LandPicture Plain(byte value)
    {
        byte[] pixels = new byte[LandThumbnails.Side * LandThumbnails.Side * 4];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = i % 4 == 3 ? (byte)255 : value;
        }

        return new LandPicture(LandThumbnails.Side, pixels, []);
    }
}
