// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects.Forge.Outcomes;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class SmithBreakTests
{
    [Fact]
    public void Cut_EveryItem_PiecesCoverTheShapeExactlyOnce()
    {
        ItemCells cells = new();
        ItemPieces pieces = new();
        foreach ((uint id, CompiledItemVectorArt item) in SmithStageShots.Items())
        {
            ItemRasterizer.Rasterize(cells, item, SmithStageShots.Level);
            pieces.Cut(cells);

            pieces.Count.Should().BeInRange(6, 10, $"item {id} breaks into a handful of pieces");
            int[] held = new int[pieces.Count];
            for (int row = 0; row < ItemCells.Size; row++)
            {
                for (int column = 0; column < ItemCells.Size; column++)
                {
                    CellKind kind = cells.KindAt(column, row);
                    int painted = 0;
                    for (int i = 0; i < pieces.Count; i++)
                    {
                        PieceShade shade = new(pieces, i, heat: 0f, alpha: 1f);
                        if (kind != CellKind.Empty && shade.Shade(cells, column, row, kind, ColorRgba.White).A != 0)
                        {
                            painted++;
                            held[i]++;
                        }
                    }

                    painted.Should().Be(kind is CellKind.Body or CellKind.Outline ? 1 : 0, $"item {id}, cell {column},{row}");
                }
            }

            held.Should().OnlyContain(count => count > 0, $"item {id} has no empty piece");
        }
    }
}
