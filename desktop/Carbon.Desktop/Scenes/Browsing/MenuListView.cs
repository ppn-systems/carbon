// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Scenes.Menus;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>
/// A scrolled menu list: which rows show, the wheel and the scroll bar, hover, click and double click, and the delete
/// question over it. It does not know what its rows are.
/// </summary>
internal sealed class MenuListView(int leastRows, float rowHeight, float rowPitch, IUiSoundSink? sounds)
{
    private readonly ScrollRange _rows = new();
    private readonly UiScrollBar _scrollBar = new();
    private readonly MenuRowPointer _rowPointer = new();
    private readonly MenuDeleteQuestion _question = new();
    private DoubleClickTracker<int> _clicks;
    private UiRowList _list;
    private readonly int _least = leastRows;
    private int _visible = leastRows;
    private int _count;
    private RectangleF _scrollTrack;
    private Vector2 _pointer;

    /// <summary>Gets how many rows show at once.</summary>
    public int VisibleRows => _visible;

    /// <summary>Gets the first row that shows.</summary>
    public int First => _rows.First;

    /// <summary>Gets the row past the last one that shows.</summary>
    public int End => _rows.First + _list.Drawn;

    /// <summary>Gets the row under the pointer, or -1.</summary>
    public int Hovered => _rowPointer.Hovered;

    /// <summary>Gets the question asked before a row is deleted.</summary>
    public MenuDeleteQuestion Question => _question;

    /// <summary>Gets the height the showing rows take.</summary>
    public float Height => (_visible * rowPitch) - (rowPitch - rowHeight);

    /// <summary>Places the rows, with the scroll bar right of them.</summary>
    public void Layout(float x, float y, float width)
    {
        _list = new UiRowList(new RectangleF(x, y, width, this.Height), rowHeight, rowPitch, _rows);
        _scrollTrack = new RectangleF(x + width + 10f, y, UiScrollBar.Width, this.Height);
    }

    /// <summary>Takes a list of <paramref name="count"/> rows, keeping the place.</summary>
    public void Resize(int count)
    {
        _count = count;
        _rows.Resize(count, _visible);
    }

    /// <summary>
    /// Shows as many rows as <paramref name="room"/> holds, at least the number the list was made with and at most
    /// <paramref name="most"/>.
    /// </summary>
    public void Fit(float room, int most)
    {
        int fit = Math.Clamp((int)((room + rowPitch - rowHeight) / rowPitch), _least, most);
        if (fit != _visible)
        {
            _visible = fit;
            _rows.Resize(_count, _visible);
        }
    }

    /// <summary>Takes a new list of <paramref name="count"/> rows from the top and shows <paramref name="chosen"/>.</summary>
    public void Restart(int count, int chosen)
    {
        this.Resize(count);
        _ = _rows.MoveTo(0);
        this.Reveal(chosen);
    }

    /// <summary>Scrolls to row <paramref name="index"/>; -1 is no row.</summary>
    public void Reveal(int index)
    {
        if (index >= 0)
        {
            _ = _rows.Reveal(index);
        }
    }

    public void Wheel(float wheel)
    {
        if (Math.Abs(wheel) > 0.01f)
        {
            _ = _rows.Step(wheel > 0f ? -1 : 1);
        }
    }

    /// <summary>Gets where row <paramref name="index"/> is.</summary>
    public RectangleF Row(int index)
    {
        _ = _list.TryGetRect(index, out RectangleF row);
        return row;
    }

    /// <summary>Gives the pointer to the scroll bar and the rows, and returns the row clicked this frame.</summary>
    public MenuRowClick? Click(in MenuFrame frame)
    {
        _pointer = frame.Pointer;
        bool barUsedPointer = _scrollBar.HandlePointer(in _scrollTrack, _rows, frame.Pointer, frame.LeftPressed, frame.LeftDown);
        int clicked = _rowPointer.Update(_list, frame.Pointer, frame.LeftPressed && !barUsedPointer, sounds);
        if (clicked < 0)
        {
            return null;
        }

        return new MenuRowClick(clicked, _clicks.Click(clicked, frame.Time), this.Row(clicked));
    }

    /// <summary>
    /// Advances the question and, while it is open, takes the frame: the rows are deaf and <paramref name="answer"/> is
    /// what the player said. Returns whether the question had the frame.
    /// </summary>
    public bool UpdateQuestion(in MenuFrame frame, int width, int height, bool reducedMotion, out MenuFormAction answer)
    {
        _pointer = frame.Pointer;
        bool asking = _question.IsOpen;
        answer = _question.Update(
            frame.Keys, frame.Pointer, frame.LeftDown, frame.LeftPressed, width, height, frame.Time, reducedMotion, sounds);
        if (asking)
        {
            _rowPointer.Clear();
        }

        return asking;
    }

    /// <summary>
    /// Draws the face of each showing row and the scroll bar; a row that <paramref name="hasFace"/> says is only a line
    /// gets none.
    /// </summary>
    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin, int chosen, Func<int, bool>? hasFace = null)
    {
        for (int i = this.First; i < this.End; i++)
        {
            if (hasFace?.Invoke(i) == false)
            {
                continue;
            }

            RectangleF row = this.Row(i);
            UiRow.Draw(spriteBatch, skin, in row, hover: i == _rowPointer.Hovered, chosen: i == chosen);
        }

        _scrollBar.Draw(spriteBatch, skin, in _scrollTrack, _rows, _pointer);
    }

    /// <summary>Rings row <paramref name="index"/> when it is focused and no question is over the list.</summary>
    public void DrawFocus(GeometryBatch geometry, int index, bool focused, float time)
    {
        if (focused && !_question.IsOpen)
        {
            RectangleF row = this.Row(index);
            Ui.Menu.Widgets.MenuButton.DrawFocusRing(geometry, in row, time);
        }
    }

    /// <summary>Draws the question over everything.</summary>
    public void DrawQuestion(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas)
    {
        if (canvas.Skin is { } skin)
        {
            _question.Draw(spriteBatch, skin, font, canvas.Width, canvas.Height);
        }
    }
}
