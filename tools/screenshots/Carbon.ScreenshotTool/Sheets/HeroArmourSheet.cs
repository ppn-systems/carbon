// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary><c>hero_armour.bmp</c>: the worn sets and the face states, with silhouettes.</summary>
internal sealed class HeroArmourSheet : IShowcaseSheet
{
    private static readonly (string Label, ushort Chest, ushort Legs, ushort Feet, ushort Head)[] s_sets =
    [
        ("leather", 14, 15, 16, 13),
        ("wildhide", 315, 316, 317, 314),
        ("iron", 18, 19, 20, 17),
        ("chitin", 319, 320, 321, 318),
        ("stormscale", 323, 324, 325, 322),
        ("crystal", 22, 312, 313, 21),
    ];

    // Face states: idle, blink times, hurt, downed, sleep, eat.
    private static readonly (HeroPose Pose, Direction8 Dir)[] s_faces =
    [
        (new("idle", 0f, 0f), Direction8.South),
        (new("idle", 0f, 1f), Direction8.South),
        (new("idle", 0f, 1f), Direction8.East),
        (new("downed", 1f, 0f), Direction8.South),
        (new("sleep", 0.4f, 0f), Direction8.South),
        (new("eat", 0.1f, 0f), Direction8.South),
        (new("eat", 0.4f, 0f), Direction8.South),
        (new("eat", 0.1f, 0f), Direction8.East),
    ];

    public void Draw(SheetSurface surface)
    {
        HeroFigures figures = new(surface);
        figures.BeginPage();
        DrawCells(surface.Geometry, figures);
        DrawSilhouettes(surface.Geometry, figures);
        DrawSmall(surface.Geometry, figures);
        figures.EndPage("ARMOUR SETS (S/E/N), FACE STATES, SILHOUETTES, ART-PIXEL SIZE", "hero_armour.bmp");
    }

    private static VisualEquipmentLoadout Set(int i) => new(s_sets[i].Head, s_sets[i].Chest, s_sets[i].Legs, s_sets[i].Feet);

    private static void DrawCells(GeometryBatch geom, HeroFigures figures)
    {
        figures.BeginLarge();
        for (int i = 0; i < s_sets.Length; i++)
        {
            VisualEquipmentLoadout set = Set(i);
            for (int f = 0; f < HeroFigures.Facings.Length; f++)
            {
                figures.Draw(figures.Look(i & 1, i % 4, 2), figures.Cell((i * 3) + f, 18, 40f, 130f), HeroFigures.Facings[f], set);
            }
        }

        for (int i = 0; i < s_faces.Length; i++)
        {
            Vector2 foot = figures.Cell(i, 8, 300f, 130f);
            figures.Draw(figures.Look(1, 3, 1), foot, s_faces[i].Dir, default, s_faces[i].Pose);
        }

        geom.End();
    }

    private static void DrawSilhouettes(GeometryBatch geom, HeroFigures figures)
    {
        figures.BeginLarge();
        for (int i = 0; i < s_sets.Length * 2; i++)
        {
            _ = figures.Cell(i, 12, 440f, 130f, light: true);
        }

        geom.End();
        figures.BeginSilhouettes();
        for (int i = 0; i < s_sets.Length * 2; i++)
        {
            Vector2 foot = HeroFigures.Foot(i, 12, 440f, 130f);
            figures.Draw(figures.Look(0, 0, 1), foot, i % 2 == 0 ? Direction8.South : Direction8.East, Set(i / 2));
        }

        geom.End();
    }

    private static void DrawSmall(GeometryBatch geom, HeroFigures figures)
    {
        figures.BeginSmall();
        for (int i = 0; i < s_sets.Length * 3; i++)
        {
            Vector2 pixel = new(40f + (i * 68f), 660f);
            figures.Draw(figures.Look(0, 0, 2), pixel * HeroFigures.ArtPixel, HeroFigures.Facings[i % 3], Set(i / 3));
        }

        geom.End();
    }
}
