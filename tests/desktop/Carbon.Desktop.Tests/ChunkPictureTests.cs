// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Minimap.Land;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The picture a chunk's baked ground is turned into (prompt 284 D1).</summary>
public sealed class ChunkPictureTests
{
    [Fact]
    public void Compose_EveryNeighbourExplored_KeepsEveryPixel()
    {
        byte[] ground = new byte[ChunkPicture.PixelByteCount];
        new Random(7).NextBytes(ground);
        byte[] picture = new byte[ChunkPicture.PixelByteCount];

        ChunkPicture.Compose(new ChunkGround(ground, new byte[ChunkPicture.PixelByteCount / 4], 3, -2, ExploredNeighbours.All), picture);

        picture.Should().Equal(ground);
    }
}
