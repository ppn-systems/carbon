// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Codex.Bestiary;

/// <summary>
/// One creature in a wall of the codex, shared by the bestiary and the atlas: its figure standing still, its kills, the star
/// of a boss, and the ember bar of the chosen one. Its name is the cell's tip.
/// </summary>
internal static class CreatureCell
{
    public const float Width = 78f;
    public const float Height = 80f;

    private const float FigureSide = 72f;
    private const float FigureMiddle = 36f;

    public static string Name(in CreatureStudy study) => study.Knows.Seen
        ? GameText.MonsterName(study.Monster.Id, study.Monster.DisplayName)
        : GameText.Get("codex.unknown_entry");

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF cell, MonsterDefinition monster, bool hover, bool chosen)
    {
        UiRow.Draw(spriteBatch, skin, in cell, hover, chosen);
        if (monster.IsBoss)
        {
            UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Star, new Vector2(cell.Right - 10f, cell.Y + 10f), UiPalette.TextWarm);
        }
    }

    public static void DrawFigure(GeometryBatch batch, IVectorArtLibrary art, in CreatureStudy study, in RectangleF cell) =>
        CreatureFigure.Draw(
            batch, art, study.Monster.ArchetypeId, study.Knows.Seen,
            new Vector2(cell.X + (cell.Width * 0.5f), cell.Y + FigureMiddle), FigureSide, in cell, 0f);

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, in CreatureStudy study, in RectangleF cell)
    {
        if (study.Knows.Kills > 0U)
        {
            CodexText.Count(
                spriteBatch, font, study.Knows.Kills, new RectangleF(cell.X, cell.Bottom - 20f, cell.Width - 5f, 18f), UiPalette.TextMuted);
        }
    }
}
