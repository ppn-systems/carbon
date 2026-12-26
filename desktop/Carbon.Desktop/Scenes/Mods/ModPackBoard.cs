// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Scenes.Mods;

/// <summary>The two columns of the Mods screen, available and chosen, under the pointer and drawn pass by pass.</summary>
internal sealed class ModPackBoard : IDisposable
{
    private const float DoubleClickSeconds = 0.35f;

    private readonly Action _moved;
    private readonly ModPackIconCache _icons = new();
    private readonly ModPackRowPainter _painter = new(ModPackRowStyle.Screen);
    private readonly ModPackColumnPainter _available;
    private readonly ModPackColumnPainter _chosen;
    private string? _lastClickedId;
    private float _lastClickTime = -10f;

    /// <summary>Lists the packs of <paramref name="state"/> and says <paramref name="moved"/> when a click moves one.</summary>
    public ModPackBoard(SettingsModState state, Action moved)
    {
        _moved = moved ?? throw new ArgumentNullException(nameof(moved));
        this.Packs = new ModPackList(state);
        this.Cursor = new ModPackCursor(this.Packs);
        _available = new ModPackColumnPainter(_painter, ModPackColumnStyle.Screen, this.Packs, this.Cursor, ModPackColumn.Available);
        _chosen = new ModPackColumnPainter(_painter, ModPackColumnStyle.Screen, this.Packs, this.Cursor, ModPackColumn.Chosen);
    }

    /// <summary>Gets the list the two columns show.</summary>
    public ModPackList Packs { get; }

    /// <summary>Gets the row the keys act on.</summary>
    public ModPackCursor Cursor { get; }

    /// <summary>Gets or sets the device pack icons are loaded on.</summary>
    public IGraphicsDevice? Device { get; set; }

    /// <summary>Computes the emblem rectangle for visible slot <paramref name="slot"/> in Available (for tests).</summary>
    public RectangleF AvailableEmblemRect(int slot)
    {
        _ = _available.Rows.TryGetRect(_available.Rows.Range.First + slot, out RectangleF row);
        return _painter.Emblem(in row);
    }

    /// <summary>Places the columns between the band's edges, each <paramref name="width"/> wide.</summary>
    public void Layout(float left, float right, float width, float bandTop, float bandBottom)
    {
        float listTop = bandTop + 50f;
        float listHeight = bandBottom - 28f - listTop;
        RectangleF leftHeader = new(left, bandTop + 12f, width, 32f);
        RectangleF rightHeader = new(right, bandTop + 12f, width, 32f);
        _available.Place(in leftHeader, new RectangleF(left, listTop, width, listHeight));
        _chosen.Place(in rightHeader, new RectangleF(right, listTop, width, listHeight));
    }

    /// <summary>Lists the packs afresh, from the top, with no row under the keys.</summary>
    public void Relist(string query)
    {
        this.Packs.Sync(query);
        this.Packs.Rewind();
        this.Cursor.Clear();
    }

    /// <summary>Forgets the icons loaded, before the packs are read again.</summary>
    public void ForgetIcons() => _icons.Clear();

    /// <summary>Scrolls the column under <paramref name="pointer"/> by the wheel.</summary>
    public void Scroll(Vector2 pointer, float wheel)
    {
        if (MathF.Abs(wheel) > 0.01f && !_chosen.Scroll(pointer, wheel > 0f ? -1 : 1))
        {
            _ = _available.Scroll(pointer, wheel > 0f ? -1 : 1);
        }
    }

    /// <summary>Takes the pointer: the scrollbars, then a click on a row, at <paramref name="time"/>.</summary>
    public void Point(Vector2 pointer, bool pressed, bool down, float time)
    {
        bool barUsedPointer = _available.DragBar(pointer, pressed, down);
        barUsedPointer |= _chosen.DragBar(pointer, pressed, down);
        if (pressed && !barUsedPointer)
        {
            this.Click(pointer, time);
        }
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin, Vector2 pointer)
    {
        _available.DrawHeaderPlate(spriteBatch, skin);
        _chosen.DrawHeaderPlate(spriteBatch, skin);
        _available.DrawFrame(spriteBatch, skin);
        _chosen.DrawFrame(spriteBatch, skin);
        _available.DrawRows(spriteBatch, skin, pointer);
        _chosen.DrawRows(spriteBatch, skin, pointer);
        _available.DrawBar(spriteBatch, skin, pointer);
        _chosen.DrawBar(spriteBatch, skin, pointer);
    }

    /// <summary>Draws the icons, last of the skins so SpriteBatch does not alternate atlas textures per row.</summary>
    public void DrawIcons(SpriteBatch spriteBatch)
    {
        _available.DrawIcons(spriteBatch, _icons, this.Device);
        _chosen.DrawIcons(spriteBatch, _icons, this.Device);
    }

    public void DrawMarks(GeometryBatch geometry, BitmapFont font, Vector2 pointer, float time)
    {
        _available.DrawMarks(geometry, font, pointer, time, _icons, this.Device);
        _chosen.DrawMarks(geometry, font, pointer, time, _icons, this.Device);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        _available.DrawHeader(spriteBatch, font);
        _chosen.DrawHeader(spriteBatch, font);
        _available.DrawTexts(spriteBatch, font);
        _chosen.DrawTexts(spriteBatch, font);
    }

    public void Dispose() => _icons.Dispose();

    private void Click(Vector2 pointer, float time)
    {
        if (_available.Rows.TryHit(pointer, out int index))
        {
            _ = _available.Rows.TryGetRect(index, out RectangleF row);
            ModPackRow pack = this.Packs.Available[index];
            this.Cursor.Put(pack);
            bool doubleClicked = this.IsDoubleClick(pack.Id, time);
            if ((_painter.Emblem(in row).Contains(pointer) || doubleClicked) && this.Cursor.Activate())
            {
                _moved();
            }

            return;
        }

        if (!_chosen.Rows.TryHit(pointer, out index) || this.Packs.Chosen[index].IsLocked)
        {
            return;
        }

        _ = _chosen.Rows.TryGetRect(index, out RectangleF chosenRow);
        ModPackRow chosen = this.Packs.Chosen[index];
        this.Cursor.Put(chosen);

        RectangleF emblem = _painter.Emblem(in chosenRow);
        SelectedEmblemAction arrow = ModPackEmblemRenderer.HitTestSelectedEmblem(
            in emblem, pointer, this.Packs.CanMoveUp(chosen.Id), this.Packs.CanMoveDown(chosen.Id));
        bool twice = this.IsDoubleClick(chosen.Id, time);
        bool changed = arrow is SelectedEmblemAction.MoveLeft || (arrow == SelectedEmblemAction.None && twice)
            ? this.Cursor.Activate()
            : this.Packs.Press(chosen.Id, arrow);
        if (changed)
        {
            _moved();
        }
    }

    private bool IsDoubleClick(string id, float time)
    {
        bool twice = string.Equals(_lastClickedId, id, StringComparison.Ordinal) && (time - _lastClickTime) < DoubleClickSeconds;
        _lastClickedId = id;
        _lastClickTime = time;
        return twice;
    }
}
