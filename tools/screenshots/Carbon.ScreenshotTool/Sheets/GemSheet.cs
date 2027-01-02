// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// <c>gems.bmp</c>: every gem kind (a column) at its five levels, at the size of a bag cell and enlarged, on the cell background.
/// </summary>
internal sealed class GemSheet : IShowcaseSheet
{
    private const float ColumnWidth = 104f;
    private const float Left = 20f;
    private const float EnlargedScale = 1.5f;
    private const float EnlargedTop = 52f;
    private const float EnlargedStep = 72f;
    private const float ActualTop = 430f;
    private const float ActualStep = 52f;

    public void Draw(SheetSurface surface)
    {
        surface.Clear(SheetColours.Page);
        ItemCellState[] states = States(surface);
        using (NineSliceUiSkin skin = NineSliceUiSkin.Load(surface.Device, surface.Resources))
        {
            surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
            for (int i = 0; i < states.Length; i++)
            {
                RectangleF enlarged = Enlarged(i);
                RectangleF actual = Actual(i);
                ItemCell.Draw(surface.Sprites, skin, in enlarged, in states[i]);
                ItemCell.Draw(surface.Sprites, skin, in actual, in states[i]);
            }

            surface.Sprites.End();
        }

        surface.Geometry.Begin(surface.Screen);
        for (int i = 0; i < states.Length; i++)
        {
            RectangleF enlarged = Enlarged(i);
            RectangleF actual = Actual(i);
            ItemCell.DrawIcon(surface.Geometry, surface.Art, in enlarged, in states[i], GearSamples.StillTime, GraphicsQuality.High);
            ItemCell.DrawIcon(surface.Geometry, surface.Art, in actual, in states[i], GearSamples.StillTime, GraphicsQuality.High);
        }

        surface.Geometry.End();
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            float centre = Left + (kind * ColumnWidth) + (ColumnWidth * 0.5f);
            surface.CentredLabel(((GemKind)kind).ToString(), centre, 30f, SheetColours.White, 0.9f);
        }

        surface.Sprites.End();
        surface.Save("gems.bmp");
    }

    private static ItemCellState[] States(SheetSurface surface)
    {
        ItemCellState[] states = new ItemCellState[Gem.Kinds * Gem.Levels];
        for (int i = 0; i < states.Length; i++)
        {
            Gem gem = Gem.Of((GemKind)(i % Gem.Kinds), (i / Gem.Kinds) + 1);
            states[i] = ItemCellState.OfStack(surface.Items, surface.Items.Gems.ItemOf(gem));
        }

        return states;
    }

    private static RectangleF Enlarged(int index) => Cell(index, ItemCell.Medium * EnlargedScale, EnlargedTop, EnlargedStep);

    private static RectangleF Actual(int index) => Cell(index, ItemCell.Medium, ActualTop, ActualStep);

    private static RectangleF Cell(int index, float side, float top, float step)
    {
        float x = Left + (index % Gem.Kinds * ColumnWidth) + ((ColumnWidth - side) * 0.5f);
        return new RectangleF(x, top + (index / Gem.Kinds * step), side, side);
    }
}
