// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Shots;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// What others see of a player (<c>signs.bmp</c> from <c>--showcase</c>, ADR-169): weakness and blindness alone and with
/// burning and poison, on a fair and a dark hero by day and by night, and the shots two duellists fire at each other as one
/// of them sees them. Night is the ground and the figure under the same deep blue.
/// </summary>
internal sealed class SignSheet : IShowcaseSheet
{
    private const float Zoom = 3f;
    private const float Top = 40f;
    private const float Row = 120f;

    // base_hero.cvg.json worldHeight, as the world passes it.
    private const float HeroHeight = 35f;

    private static readonly ActorVisualEffectMask s_pains = ActorVisualEffectMask.Burning | ActorVisualEffectMask.Poisoned;

    private static readonly ActorVisualEffectMask[] s_columns =
    [
        ActorVisualEffectMask.Weakened,
        ActorVisualEffectMask.Blinded,
        ActorVisualEffectMask.Weakened | s_pains,
        ActorVisualEffectMask.Blinded | s_pains,
        ActorVisualEffectMask.Weakened | ActorVisualEffectMask.Blinded | s_pains,
    ];

    public void Draw(SheetSurface surface)
    {
        HeroFigures heroes = new(surface);
        heroes.BeginPage();
        GeometryBatch geom = surface.Geometry;
        CharacterLook fair = heroes.Look(0, 0, 0);
        CharacterLook dark = new(fair.RaceId, fair.BodyType, [0, 0, 0, 3]);
        heroes.BeginLarge();
        for (int row = 0; row < 4; row++)
        {
            float top = Top + (row * Row);
            for (int column = 0; column < s_columns.Length; column++)
            {
                Vector2 foot = heroes.Cell(column, s_columns.Length, top, Row);
                SignLevels signs = SignLevels.Whole(s_columns[column]);
                ActorStatusPainter.DrawBehind(geom, foot, 7f, HeroHeight, in signs, 0f, 3UL);
                heroes.Draw((row & 1) == 0 ? fair : dark, foot, Direction8.South, default);
                ActorStatusPainter.Draw(geom, foot, 7f, HeroHeight, in signs, 0f, 3UL);
                if (row >= 2)
                {
                    Dim(geom, column, s_columns.Length, top);
                }
            }
        }

        // The duel, as the fair hero sees it: their own arrow flies right, the opponent's comes back edged.
        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        for (int half = 0; half < 2; half++)
        {
            float top = Top + (4 * Row);
            Vector2 cell = heroes.Cell(half, 2, top, Row);
            Vector2 left = cell - new Vector2(70f, 0f);
            Vector2 right = cell + new Vector2(70f, 0f);
            heroes.Draw(fair, left, Direction8.East, default);
            heroes.Draw(dark, right, Direction8.West, default);
            Arrow(geom, record, cell + new Vector2(-20f, -20f), 1f, hostile: false);
            Arrow(geom, record, cell + new Vector2(20f, -10f), -1f, hostile: true);
            if (half == 1)
            {
                Dim(geom, half, 2, top);
            }
        }

        geom.End();
        heroes.EndPage("SIGNS ON OTHERS (FAIR AND DARK HERO, DAY THEN NIGHT) AND THE SHOTS OF A DUEL", "signs.bmp");
    }

    private static void Arrow(GeometryBatch geom, PixelQuad[] record, Vector2 at, float way, bool hostile)
    {
        PixelSurface pixels = new(record, HeroFigures.ArtPixel);
        ShotPainter.Paint(ref pixels, at, new Vector2(way * 200f, 0f), ShotTable.Of(1), second: false, hostile, default);
        for (int i = 0; i < pixels.Quads; i++)
        {
            PixelQuad quad = record[i];
            geom.FillRectangle(
                new RectangleF(quad.X * HeroFigures.ArtPixel, quad.Y * HeroFigures.ArtPixel, quad.Width * HeroFigures.ArtPixel, quad.Height * HeroFigures.ArtPixel),
                quad.Colour);
        }
    }

    private static void Dim(GeometryBatch geom, int column, int columns, float top)
    {
        float width = 1280f / columns;
        geom.FillRectangle(
            new RectangleF(((column * width) + 2f) / Zoom, (top + 2f) / Zoom, (width - 4f) / Zoom, Math.Max(0f, Row - 4f) / Zoom),
            new ColorRgba(10, 16, 44, 120));
    }
}
