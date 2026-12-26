// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary>The grid the animation pages share: a label column, cells for eight moments and one rig height.</summary>
internal static class AnimationGrid
{
    public const float Zoom = 2f;
    public const float LabelWidth = 150f;
    public const float FirstRowY = 64f;
    public const float RowHeight = 104f;
    public const int Columns = 8;
    public const float FrameDt = 1f / 120f;
    public const float HitWindowSeconds = 0.16f;
    public const int JumpSlots = 2; // a jump row is two rows tall so the apex stays inside its cell
    public const float TransitionDt = 1f / 30f;

    // Every rig is drawn at one sheet height, so poses compare across sizes.
    public const float RigHeight = 34f;
    private const float ColWidth = 140f;

    /// <summary>Gets the rig of a row: a monster id, or 0 for the hero.</summary>
    public static bool TryRig(VectorArtLibrary art, ushort rigId, out CompiledVectorRig rig)
    {
        CompiledVectorRig? found = rigId == 0 ? art.DefaultCharacterRig : (art.TryGetMonster(rigId, out CompiledVectorRig? monster) ? monster : null);
        rig = found!;
        return found is not null;
    }

    public static Vector2 CellFoot(int row, int col) =>
        new((LabelWidth + (col * ColWidth) + (ColWidth * 0.5f)) / Zoom, (FirstRowY + (row * RowHeight) + (RowHeight * 0.84f)) / Zoom);

    /// <summary>Clears the page and draws the empty cells; the geometry batch stays begun, at the grid's zoom.</summary>
    public static void Begin(SheetSurface surface, int rows, int slots = 1)
    {
        surface.Clear(SheetColours.Page);
        surface.Geometry.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * surface.Screen);
        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < Columns; col++)
            {
                float x = LabelWidth + (col * ColWidth);
                float y = FirstRowY + (row * slots * RowHeight);
                RectangleF cell = new((x + 3f) / Zoom, (y + 3f) / Zoom, (ColWidth - 6f) / Zoom, ((slots * RowHeight) - 6f) / Zoom);
                surface.Geometry.FillRectangle(cell, SheetColours.Cell);
            }
        }
    }

    /// <summary>Writes the title and the labels of the rows and columns, and saves the page.</summary>
    public static void End(
        SheetSurface surface, string title, int rows, Func<int, string> rowLabel, Func<int, string> colLabel, string file, int slots = 1)
    {
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label(title, new Vector2(16f, 14f), SheetColours.Gold, 1.1f);
        for (int col = 0; col < Columns; col++)
        {
            surface.Label(colLabel(col), new Vector2(LabelWidth + (col * ColWidth) + 8f, FirstRowY - 18f), SheetColours.Cyan, 0.8f);
        }

        for (int row = 0; row < rows; row++)
        {
            surface.Label(rowLabel(row), new Vector2(12f, FirstRowY + (row * slots * RowHeight) + 40f), SheetColours.White, 0.9f);
        }

        surface.Sprites.End();
        surface.Save(file);
    }
}
