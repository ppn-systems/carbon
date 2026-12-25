// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Draws the showing rows of one column of a mod picker, pass by pass: the rows, the packs' own icons, the marks with the
/// ring of the row under the keys, and the texts.
/// </summary>
internal sealed class ModPackColumnPainter(ModPackRowPainter painter, ModPackList packs, ModPackCursor cursor)
{
    /// <summary>Draws the rows in a skin pass.</summary>
    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, UiRowList rows, IReadOnlyList<ModPackRow> column, Vector2 pointer)
    {
        ArgumentNullException.ThrowIfNull(column);
        for (int i = rows.Range.First; i < rows.Range.First + rows.Drawn; i++)
        {
            _ = rows.TryGetRect(i, out RectangleF row);
            painter.DrawSkin(spriteBatch, skin, in row, column[i], row.Contains(pointer), cursor.IsOn(column[i]));
        }
    }

    /// <summary>Draws the packs' own icons, after the skin of every row so the atlas is bound once.</summary>
    public void DrawIcons(
        SpriteBatch spriteBatch, UiRowList rows, IReadOnlyList<ModPackRow> column, ModPackIconCache? icons, IGraphicsDevice? device)
    {
        ArgumentNullException.ThrowIfNull(column);
        for (int i = rows.Range.First; i < rows.Range.First + rows.Drawn; i++)
        {
            _ = rows.TryGetRect(i, out RectangleF row);
            painter.DrawIcon(spriteBatch, in row, column[i], icons, device);
        }
    }

    /// <summary>Draws the emblems, arrows, locks and badges, and the focus ring.</summary>
    public void DrawMarks(
        GeometryBatch geometry,
        BitmapFont font,
        UiRowList rows,
        IReadOnlyList<ModPackRow> column,
        Vector2 pointer,
        float time,
        ModPackIconCache? icons,
        IGraphicsDevice? device)
    {
        ArgumentNullException.ThrowIfNull(column);
        for (int i = rows.Range.First; i < rows.Range.First + rows.Drawn; i++)
        {
            _ = rows.TryGetRect(i, out RectangleF row);
            bool focused = cursor.IsOn(column[i]);
            painter.DrawGeometry(geometry, font, in row, column[i], packs, pointer, focused, icons, device);
            if (focused)
            {
                MenuButton.DrawFocusRing(geometry, in row, time);
            }
        }
    }

    /// <summary>Draws the rows' texts.</summary>
    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, UiRowList rows, IReadOnlyList<ModPackRow> column)
    {
        ArgumentNullException.ThrowIfNull(column);
        for (int i = rows.Range.First; i < rows.Range.First + rows.Drawn; i++)
        {
            _ = rows.TryGetRect(i, out RectangleF row);
            painter.DrawText(spriteBatch, font, in row, column[i]);
        }
    }
}
