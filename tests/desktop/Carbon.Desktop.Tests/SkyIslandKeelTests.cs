// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The rock teeth under the sky island stand where they stand, whatever part of the rim the camera sees.</summary>
public sealed class SkyIslandKeelTests
{
    private const float TileSize = 32f;
    private const int ViewTiles = 8;

    [Fact]
    public void DrawFloatingIslandUnderside_ViewMovedOneTile_DrawsTheSameTeethWhereBothViewsSee()
    {
        ChunkWorld2D world = new(new SkyhavenGenerator(), tileSize: TileSize);
        using GeometryCapture capture = new();
        int compared = 0;
        for (int left = -56; left < 48; left++)
        {
            string[] here = Teeth(capture, world, left, left);
            string[] beside = Teeth(capture, world, left + 1, left);

            compared += here.Length;
            beside.Should().Equal(here, $"the view starting at column {left} and the one beside it see the same rim");
        }

        compared.Should().BeGreaterThan(0, "the walk passes the south rim");
    }

    // The corners that lie in the columns both a view at <paramref name="from"/> and one a column further see.
    private static string[] Teeth(GeometryCapture capture, ChunkWorld2D world, int from, int shared)
    {
        IReadOnlyList<VertexColor> vertices = capture.Draw(batch => SkyCloudRenderer.DrawFloatingIslandUnderside(
            batch, world, TileSize, from * TileSize, (from + ViewTiles) * TileSize, -64f * TileSize, 64f * TileSize, animTime: 0f));
        float minX = (shared - 1) * TileSize;
        float maxX = (shared + ViewTiles + 2) * TileSize;
        return
        [
            .. vertices.Where(v => v.Position.X >= minX && v.Position.X <= maxX)
                .Select(v => FormattableString.Invariant($"{v.Position.X:0.##},{v.Position.Y:0.##}"))
                .Order(StringComparer.Ordinal),
        ];
    }
}
