// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary><c>hero_styles.bmp</c>: every hairstyle in three facings on both bodies and every head piece, with silhouettes.</summary>
internal sealed class HeroStylesSheet : IShowcaseSheet
{
    // Item ids of the shipped catalogue (items.json): an offline capture has no config sync.
    private static readonly ushort[] s_heads = [13, 314, 17, 21, 187, 322, 186, 318];

    public void Draw(SheetSurface surface)
    {
        HeroFigures figures = new(surface);
        figures.BeginPage();
        DrawCells(surface.Geometry, figures);
        DrawSilhouettes(surface.Geometry, figures);
        DrawSmall(surface.Geometry, figures);
        figures.EndPage("HAIR (4 STYLES x S/E/N x 2 BODIES), HEAD PIECES, SILHOUETTES, ART-PIXEL SIZE", "hero_styles.bmp");
    }

    private static void DrawCells(GeometryBatch geom, HeroFigures figures)
    {
        figures.BeginLarge();
        for (int body = 0; body < figures.Bodies && body < 2; body++)
        {
            for (int style = 0; style < 4; style++)
            {
                for (int f = 0; f < HeroFigures.Facings.Length; f++)
                {
                    Vector2 foot = figures.Cell((style * 3) + f, 12, 40f + (body * 130f), 128f);
                    figures.Draw(figures.Look(body, style, body == 0 ? 0 : 1), foot, HeroFigures.Facings[f], default);
                }
            }
        }

        for (int i = 0; i < s_heads.Length; i++)
        {
            VisualEquipmentLoadout head = new(HeadId: s_heads[i]);
            figures.Draw(figures.Look(0, 0, 1), figures.Cell(i, 8, 300f, 120f), Direction8.South, head);
            figures.Draw(figures.Look(0, 0, 1), figures.Cell(i, 8, 420f, 120f), Direction8.East, head);
        }

        geom.End();
    }

    private static void DrawSilhouettes(GeometryBatch geom, HeroFigures figures)
    {
        figures.BeginLarge();
        for (int i = 0; i < s_heads.Length; i++)
        {
            _ = figures.Cell(i, 8, 540f, 115f, light: true);
        }

        geom.End();
        figures.BeginSilhouettes();
        for (int i = 0; i < s_heads.Length; i++)
        {
            figures.Draw(figures.Look(0, 0, 1), HeroFigures.Foot(i, 8, 540f, 115f), Direction8.South, new(HeadId: s_heads[i]));
        }

        geom.End();
    }

    private static void DrawSmall(GeometryBatch geom, HeroFigures figures)
    {
        figures.BeginSmall();
        for (int body = 0; body < 2; body++)
        {
            for (int i = 0; i < 12; i++)
            {
                Vector2 pixel = new(30f + (i * 34f) + (body * 440f), 700f);
                figures.Draw(figures.Look(body, i / 3, body == 0 ? 0 : 1), pixel * HeroFigures.ArtPixel, HeroFigures.Facings[i % 3], default);
            }
        }

        for (int i = 0; i < s_heads.Length; i++)
        {
            Vector2 pixel = new(920f + (i * 44f), 700f);
            figures.Draw(figures.Look(0, 0, 1), pixel * HeroFigures.ArtPixel, Direction8.South, new(HeadId: s_heads[i]));
        }

        geom.End();
    }
}
