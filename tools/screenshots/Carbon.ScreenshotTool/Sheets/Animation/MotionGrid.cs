// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary>
/// The page the sheets of ADR-179 share: one row for each build in eight moments, and one more in solid black so that
/// the shape alone has to carry the motion.
/// </summary>
internal static class MotionGrid
{
    public const int Columns = 8;
    private const float Zoom = 2f;
    private const float LabelWidth = 150f;
    private const float FirstRowY = 52f;
    private const float RowHeight = 83f;
    private const float ColWidth = 140f;

    // One figure of each build: the hero, then a monster of each other kind.
    public static readonly (ushort RigId, string Label)[] Builds =
    [
        (0, "person"),
        (WorldActorCatalog.RockGolem, "giant"),
        (WorldActorCatalog.FrostWolf, "beast"),
        (110, "crawler"),
        (128, "flyer"),
        (112, "swimmer"),
        (WorldActorCatalog.WildSlime, "ooze"),
    ];

    // The solid black row repeats the beast, whose outline changes the most.
    public const int BlackOf = 2;

    public static int Rows => Builds.Length + 1;

    /// <summary>Gets which build a row draws.</summary>
    public static int Build(int row) => row == Builds.Length ? BlackOf : row;

    /// <summary>Draws the page: <paramref name="figure"/> gives the figure of a row in a column.</summary>
    public static void Page(SheetSurface surface, string title, string file, Func<int, string> moment, Func<int, int, Figure> figure)
    {
        Row[] rows = new Row[Rows];
        for (int row = 0; row < rows.Length; row++)
        {
            bool black = row == Builds.Length;
            rows[row] = new Row(black ? Builds[BlackOf].Label + ", black" : Builds[row].Label, black);
        }

        Page(surface, title, file, moment, rows, (batch, foot, row, col) => Draw(surface, figure(Build(row), col), foot));
    }

    /// <summary>Draws a page of rows of one's own: <paramref name="draw"/> draws a row's figure of a column on its foot.</summary>
    public static void Page(
        SheetSurface surface, string title, string file, Func<int, string> moment, IReadOnlyList<Row> rows,
        Action<GeometryBatch, Vector2, int, int> draw)
    {
        surface.Clear(SheetColours.Page);
        surface.Geometry.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * surface.Screen);
        for (int row = 0; row < rows.Count; row++)
        {
            bool black = rows[row].Black;
            for (int col = 0; col < Columns; col++)
            {
                RectangleF cell = new(
                    (LabelWidth + (col * ColWidth) + 3f) / Zoom,
                    (FirstRowY + (row * RowHeight) + 2f) / Zoom,
                    (ColWidth - 6f) / Zoom,
                    (RowHeight - 4f) / Zoom);
                surface.Geometry.FillRectangle(cell, black ? new ColorRgba(225, 225, 225, 255) : SheetColours.Cell);
                Vector2 foot = Foot(row, col);
                surface.Geometry.FillCircle(foot + new Vector2(1f, 1f), 8f, new ColorRgba(0, 0, 0, 70), 12);
                int body = surface.Geometry.BeginVeil();
                draw(surface.Geometry, foot, row, col);
                if (black)
                {
                    _ = surface.Geometry.TintBelow(body, float.MinValue, SheetColours.Black, 1f);
                }
            }
        }

        surface.Geometry.End();
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label(title, new Vector2(16f, 10f), SheetColours.Gold, 1f);
        for (int col = 0; col < Columns; col++)
        {
            surface.Label(moment(col), new Vector2(LabelWidth + (col * ColWidth) + 8f, FirstRowY - 16f), SheetColours.Cyan, 0.75f);
        }

        for (int row = 0; row < rows.Count; row++)
        {
            surface.Label(rows[row].Label, new Vector2(12f, FirstRowY + (row * RowHeight) + 32f), SheetColours.White, 0.85f);
        }

        surface.Sprites.End();
        surface.Save(file);
    }

    /// <summary>Draws one figure as the world would, shove and squash included.</summary>
    public static void Draw(SheetSurface surface, in Figure figure, Vector2 foot, float hitFlash = 0f) =>
        VectorRigRenderer.DrawEntityRig(
            surface.Geometry, figure.Rig, foot + figure.Shove, figure.Facing, figure.Clip, figure.Time, figure.Normalized,
            targetHeightOverride: AnimationGrid.RigHeight, hitFlash: hitFlash, extraStretch: figure.Squash, layers: figure.Layers);

    private static Vector2 Foot(int row, int col) =>
        new((LabelWidth + (col * ColWidth) + (ColWidth * 0.5f)) / Zoom, (FirstRowY + (row * RowHeight) + (RowHeight * 0.84f)) / Zoom);

    /// <summary>A row of a page: its label, and whether its figures are drawn in solid black.</summary>
    internal readonly record struct Row(string Label, bool Black = false);

    /// <summary>One figure as the world would draw it in one moment.</summary>
    internal readonly record struct Figure(CompiledVectorRig Rig, Direction8 Facing, string Clip, float Time, RigPoseLayers Layers)
    {
        public bool Normalized { get; init; }

        public Vector2 Shove { get; init; }

        public Vector2? Squash { get; init; }
    }
}
