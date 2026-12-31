// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Build;

/// <summary>The row under the strip: the brushes, the pages of the category and the turn of the piece.</summary>
internal sealed class BuildControlsView
{
    private static readonly BuildDrawMode[] s_brushes =
    [
        BuildDrawMode.SingleTile,
        BuildDrawMode.Line,
        BuildDrawMode.EmptyRectangle,
        BuildDrawMode.FilledRectangle,
    ];

    private static readonly string[] s_brushKeys =
    [
        "build.palette.draw.single",
        "build.palette.draw.line",
        "build.palette.draw.empty_rect",
        "build.palette.draw.filled_rect",
    ];

    private static readonly string[] s_directionKeys =
    [
        "build.palette.dir.north",
        "build.palette.dir.east",
        "build.palette.dir.south",
        "build.palette.dir.west",
    ];

    private readonly CachedText _direction = new();

    public static bool TryClick(Vector2 mouse, in RectangleF panel, BuildPaletteState state, BuildPieceList pieces)
    {
        for (int i = 0; i < s_brushes.Length; i++)
        {
            if (BuildPaletteLayout.GetDrawModeRect(in panel, i).Contains(mouse))
            {
                state.DrawMode = s_brushes[i];
                state.CancelDrag();
                return true;
            }
        }

        if (BuildPaletteLayout.GetRotateRect(in panel).Contains(mouse))
        {
            state.RotateClockwise();
            return true;
        }

        if (pieces.Pages > 1 && UiPager.HitTest(BuildPaletteLayout.GetPagerRect(in panel), mouse, pieces.Page, pieces.Pages) is int step and not 0)
        {
            state.CategoryPage = pieces.Page + step;
            return true;
        }

        return false;
    }

    public static void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, BuildPaletteState state, BuildPieceList pieces, in RectangleF panel, Vector2? mouse)
    {
        for (int i = 0; i < s_brushes.Length; i++)
        {
            RectangleF chip = BuildPaletteLayout.GetDrawModeRect(in panel, i);
            UiChip.Draw(spriteBatch, skin, in chip, state.DrawMode == s_brushes[i], mouse is { } at && chip.Contains(at));
        }

        if (pieces.Pages > 1)
        {
            UiPager.Draw(spriteBatch, skin, BuildPaletteLayout.GetPagerRect(in panel), pieces.Page, pieces.Pages, mouse, pointerDown: false);
        }

        RectangleF turn = BuildPaletteLayout.GetRotateRect(in panel);
        UiChip.Draw(spriteBatch, skin, in turn, on: false, mouse is { } rotate && turn.Contains(rotate));
        UiKeyCap.Draw(spriteBatch, skin, KeyRect(in turn));
    }

    public static void DrawGeometry(GeometryBatch batch, BuildPaletteState state, in RectangleF panel)
    {
        RectangleF turn = BuildPaletteLayout.GetRotateRect(in panel);
        BuildPaletteGlyphs.DrawDirectionArrow(batch, state.Rotation, new Vector2(KeyRect(in turn).Right + 14f, turn.Y + (turn.Height * 0.5f)), UiPalette.TextWarm);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, BuildPaletteState state, BuildPieceList pieces, in RectangleF panel)
    {
        for (int i = 0; i < s_brushes.Length; i++)
        {
            UiChip.DrawText(spriteBatch, font, GameText.Get(s_brushKeys[i]), BuildPaletteLayout.GetDrawModeRect(in panel, i), state.DrawMode == s_brushes[i]);
        }

        if (pieces.Pages > 1)
        {
            UiPager.DrawText(spriteBatch, font, BuildPaletteLayout.GetPagerRect(in panel), pieces.Page, pieces.Pages);
        }

        RectangleF turn = BuildPaletteLayout.GetRotateRect(in panel);
        RectangleF key = KeyRect(in turn);
        UiKeyCap.DrawText(spriteBatch, font, GameText.Get("build.palette.rotate_key"), in key);
        string direction = GameText.Get(s_directionKeys[(int)state.Rotation % s_directionKeys.Length]);
        RectangleF label = new(key.Right + 24f, turn.Y, turn.Right - key.Right - 28f, turn.Height);
        UiText.DrawCenteredTruncatedText(
            spriteBatch,
            font,
            _direction.Format("build.palette.rotate", new TextArg("dir", direction)),
            in label,
            label.Width,
            UiPalette.TextPrimary,
            UiPalette.TextOutline,
            UiMetrics.BodyScale);
    }

    private static RectangleF KeyRect(in RectangleF turn) =>
        new(turn.X + UiMetrics.Space1, turn.Y + ((turn.Height - UiKeyCap.Height) * 0.5f), UiKeyCap.Height + 4f, UiKeyCap.Height);
}
