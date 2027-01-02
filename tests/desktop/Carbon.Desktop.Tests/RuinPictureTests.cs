// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.App.Rendering.World.Ruins;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class RuinPictureTests
{
    [Fact]
    public async Task Every_picture_is_painted_on_entering_and_let_go_on_leaving()
    {
        RuinPictures pictures = new();
        Assert.Null(pictures.Of(RuinPieceKind.HomeHearth, 0));

        pictures.Stand(underworld: true);
        await pictures.Painting.ConfigureAwait(true);

        foreach (RuinPieceKind kind in Enum.GetValues<RuinPieceKind>())
        {
            for (int look = 0; look < RuinPiecePainter.Looks; look++)
            {
                Assert.NotNull(pictures.Of(kind, look));
            }
        }

        pictures.Stand(underworld: false);
        Assert.False(pictures.Held);
        Assert.Null(pictures.Of(RuinPieceKind.HomeHearth, 0));
    }

    [Theory]
    [InlineData((int)RuinPieceKind.HomeHearth)]
    [InlineData((int)RuinPieceKind.RootColumn)]
    [InlineData((int)RuinPieceKind.EmberBowl)]
    [InlineData((int)RuinPieceKind.GatePillar)]
    [InlineData((int)RuinPieceKind.MinersShelter)]
    [InlineData((int)RuinPieceKind.LeftThing)]
    [InlineData((int)RuinPieceKind.KneelingFigure)]
    public void The_two_looks_of_a_piece_differ_and_stay_on_their_canvas(int piece)
    {
        RuinPicture first = RuinPiecePainter.Compose((RuinPieceKind)piece, 0);
        RuinPicture second = RuinPiecePainter.Compose((RuinPieceKind)piece, 1);

        Assert.False(first.Runs.ToArray().SequenceEqual(second.Runs.ToArray()));
        foreach (RuinPicture picture in new[] { first, second })
        {
            // A picture cut off at an edge of its canvas would fill it: none touches its left or right side.
            Assert.All(picture.Runs.ToArray(), run =>
            {
                Assert.True(run.X > 0, $"{(RuinPieceKind)piece} row {run.Y} reaches the left side");
                Assert.True(run.X + run.Width < picture.Width, $"{(RuinPieceKind)piece} row {run.Y} reaches the right side");
            });
        }
    }
}
