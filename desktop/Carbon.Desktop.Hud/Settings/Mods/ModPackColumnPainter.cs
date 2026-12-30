// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Menu.Widgets.Emblems;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Hud.Settings.Mods;

/// <summary>
/// One column of a mod picker: its header, its frame, the rows showing, its scrollbar and what it says when empty,
/// drawn pass by pass.
/// </summary>
internal sealed class ModPackColumnPainter(
    ModPackRowPainter painter, ModPackColumnStyle style, ModPackList packs, ModPackCursor cursor, ModPackColumn column)
{
    private static readonly ColorRgba s_headerStripFill = new(14, 19, 29, 232);

    private readonly CachedText _headerText = new();
    private readonly UiScrollBar _bar = new();
    private RectangleF _header;
    private RectangleF _frame;

    /// <summary>Gets the rows showing, placed in the frame.</summary>
    public UiRowList Rows { get; private set; }

    private bool IsChosen => column == ModPackColumn.Chosen;

    private IReadOnlyList<ModPackRow> Packs => this.IsChosen ? packs.Chosen : packs.Available;

    private ScrollRange Range => this.IsChosen ? packs.ChosenRows : packs.AvailableRows;

    private RectangleF Track => new(
        _frame.Right - style.TrackRight, _frame.Y + style.TrackInset, UiScrollBar.Width, _frame.Height - (style.TrackInset * 2f));

    /// <summary>Places the header and the frame.</summary>
    public void Place(in RectangleF header, in RectangleF frame)
    {
        _header = header;
        _frame = frame;
        this.Rows = painter.Rows(in frame, this.Range);
    }

    /// <summary>Scrolls a row if <paramref name="point"/> is over the column; returns whether it moved.</summary>
    public bool Scroll(Vector2 point, int rows) => _frame.Contains(point) && this.Range.Step(rows);

    /// <summary>Takes the pointer on the scrollbar; returns whether the bar used it.</summary>
    public bool DragBar(Vector2 pointer, bool pressed, bool down)
    {
        RectangleF track = this.Track;
        return _bar.HandlePointer(in track, this.Range, pointer, pressed, down);
    }

    public void DrawHeaderPlate(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawInset(spriteBatch, in _header, s_headerStripFill, UiPalette.BorderSubtle);
    }

    public void DrawFrame(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawInset(spriteBatch, in _frame, UiPalette.SlotFill, UiPalette.BorderSubtle);
    }

    /// <summary>Draws the rows in a skin pass.</summary>
    public void DrawRows(SpriteBatch spriteBatch, NineSliceUiSkin skin, Vector2 pointer)
    {
        UiRowList rows = this.Rows;
        IReadOnlyList<ModPackRow> list = this.Packs;
        for (int i = rows.Range.First; i < rows.Range.First + rows.Drawn; i++)
        {
            _ = rows.TryGetRect(i, out RectangleF row);
            painter.DrawSkin(spriteBatch, skin, in row, list[i], row.Contains(pointer), cursor.IsOn(list[i]));
        }
    }

    public void DrawBar(SpriteBatch spriteBatch, NineSliceUiSkin skin, Vector2 pointer)
    {
        RectangleF track = this.Track;
        _bar.Draw(spriteBatch, skin, in track, this.Range, pointer);
    }

    /// <summary>Draws the packs' own icons, after the skin of every row so the atlas is bound once.</summary>
    public void DrawIcons(SpriteBatch spriteBatch, ModPackIconCache? icons, IGraphicsDevice? device)
    {
        UiRowList rows = this.Rows;
        IReadOnlyList<ModPackRow> list = this.Packs;
        for (int i = rows.Range.First; i < rows.Range.First + rows.Drawn; i++)
        {
            _ = rows.TryGetRect(i, out RectangleF row);
            painter.DrawIcon(spriteBatch, in row, list[i], icons, device);
        }
    }

    /// <summary>Draws the emblems, arrows, locks and badges, and the focus ring.</summary>
    public void DrawMarks(
        GeometryBatch geometry, BitmapFont font, Vector2 pointer, float time, ModPackIconCache? icons, IGraphicsDevice? device)
    {
        UiRowList rows = this.Rows;
        IReadOnlyList<ModPackRow> list = this.Packs;
        for (int i = rows.Range.First; i < rows.Range.First + rows.Drawn; i++)
        {
            _ = rows.TryGetRect(i, out RectangleF row);
            bool focused = cursor.IsOn(list[i]);
            painter.DrawGeometry(geometry, font, in row, list[i], packs, pointer, focused, icons, device);
            if (focused)
            {
                MenuButton.DrawFocusRing(geometry, in row, time);
            }
        }
    }

    /// <summary>Draws the column's title with the count of its packs.</summary>
    public void DrawHeader(SpriteBatch spriteBatch, BitmapFont font)
    {
        string header = _headerText.Format(
            this.IsChosen ? "settings.mods_selected_header" : "settings.mods_available_header",
            new TextArg("count", this.Packs.Count));
        UiText.DrawCenteredText(
            spriteBatch, font, header, in _header, UiPalette.TextWarm, UiPalette.TextOutline, style.HeaderScale);
    }

    /// <summary>Draws the rows' texts, or what an empty column says.</summary>
    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        UiRowList rows = this.Rows;
        IReadOnlyList<ModPackRow> list = this.Packs;
        if (list.Count == 0 && (!this.IsChosen || style.ChosenSaysEmpty))
        {
            RectangleF empty = new(
                _frame.X + style.EmptyInset, _frame.Y + style.EmptyTop, _frame.Width - (style.EmptyInset * 2f), style.EmptyHeight);
            string text = this.IsChosen ? packs.ChosenEmptyText : packs.AvailableEmptyText;
            UiText.DrawCenteredTruncatedText(
                spriteBatch, font, text, in empty, empty.Width - 16f, UiPalette.TextMuted, UiPalette.TextOutline, style.EmptyScale);
            return;
        }

        for (int i = rows.Range.First; i < rows.Range.First + rows.Drawn; i++)
        {
            _ = rows.TryGetRect(i, out RectangleF row);
            painter.DrawText(spriteBatch, font, in row, list[i]);
        }
    }
}
