// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// The Mods page of the settings window (ADR-071): the Available and Selected columns side by side, under the pointer and
/// the keys (Tab, arrows, Space, Enter).
/// </summary>
internal sealed class SettingsModsPage
{
    /// <summary>The keys are on neither button.</summary>
    public const int NoButton = -1;

    /// <summary>The Done button, after the two columns in the Tab ring.</summary>
    public const int DoneStop = 2;

    /// <summary>The window's cross, after Done.</summary>
    public const int CloseStop = 3;

    private const float PadX = 24f;
    private const float ColGap = 20f;
    private const float ColW = (ModsPanelW - (PadX * 2f) - ColGap) * 0.5f; // 406f
    private const float LeftColOffset = PadX;
    private const float RightColOffset = PadX + ColW + ColGap;
    private const float HeaderOffsetY = 52f;
    private const float HeaderH = 28f;
    private const float ListOffsetY = 86f;
    private const float ListH = 340f;

    private readonly ModPackRowPainter _painter = new(ModPackRowStyle.Window);
    private ModPackList? _packs;
    private ModPackCursor? _cursor;
    private ModPackColumnPainter? _available;
    private ModPackColumnPainter? _chosen;

    /// <summary>Gets the button the keys are on: <see cref="DoneStop"/>, <see cref="CloseStop"/> or <see cref="NoButton"/>.</summary>
    public int FocusedButton { get; private set; } = NoButton;

    /// <summary>Computes the emblem rectangle for visible slot <paramref name="slot"/> in Available (tests).</summary>
    internal static RectangleF GetAvailableEmblemRect(float ox, float oy, int slot) => EmblemRect(AvailableFrame(ox, oy), slot);

    /// <summary>Computes the emblem rectangle for visible slot <paramref name="slot"/> in Selected (tests).</summary>
    internal static RectangleF GetSelectedEmblemRect(float ox, float oy, int slot) => EmblemRect(ChosenFrame(ox, oy), slot);

    /// <summary>Shows the page from its top with nothing focused.</summary>
    public void Rewind()
    {
        _packs?.Rewind();
        _cursor?.Clear();
        this.FocusedButton = NoButton;
    }

    /// <summary>Handles a click: a row of Available is chosen, the arrows of a chosen pack move it.</summary>
    public SettingsModalAction HandleClick(Vector2 mousePos, SettingsModState state, float ox, float oy)
    {
        ModPackList packs = this.Packs(state, ox, oy);
        _cursor!.Clear();
        this.FocusedButton = NoButton;

        if (_available!.Rows.TryHit(mousePos, out int index))
        {
            return packs.Enable(packs.Available[index].Id) ? SettingsModalAction.SettingChanged : SettingsModalAction.None;
        }

        UiRowList chosen = _chosen!.Rows;
        if (!chosen.TryHit(mousePos, out index) || packs.Chosen[index].IsLocked)
        {
            return SettingsModalAction.None;
        }

        string id = packs.Chosen[index].Id;
        _ = chosen.TryGetRect(index, out RectangleF row);
        RectangleF emblem = _painter.Emblem(in row);
        SelectedEmblemAction arrow = ModPackEmblemRenderer.HitTestSelectedEmblem(in emblem, mousePos, packs.CanMoveUp(id), packs.CanMoveDown(id));
        return packs.Press(id, arrow) ? SettingsModalAction.SettingChanged : SettingsModalAction.None;
    }

    /// <summary>Scrolls the column under the pointer.</summary>
    public bool HandleScroll(int wheelDelta, Vector2 mousePos, SettingsModState state, float ox, float oy)
    {
        _ = this.Packs(state, ox, oy);
        int rows = wheelDelta > 0 ? 1 : -1;
        return wheelDelta != 0 && (_available!.Scroll(mousePos, rows) || _chosen!.Scroll(mousePos, rows));
    }

    /// <summary>Takes one frame of keys, and of the pointer on the scrollbars.</summary>
    public ModsPageRequest Update(in KeyboardSnapshot kb, Vector2 pointer, bool pressed, bool down, SettingsModState state, float ox, float oy)
    {
        _ = this.Packs(state, ox, oy);
        ModPackCursor cursor = _cursor!;
        _ = _available!.DragBar(pointer, pressed, down);
        _ = _chosen!.DragBar(pointer, pressed, down);

        if (kb.IsKeyPressed(Key.Tab))
        {
            int current = cursor.Column switch
            {
                ModPackColumn.Available => 0,
                ModPackColumn.Chosen => 1,
                ModPackColumn.None or _ => this.FocusedButton,
            };
            int stop = cursor.Tab(current, kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight), before: 0, after: 2);
            this.FocusedButton = stop >= DoneStop ? stop : NoButton;
            return ModsPageRequest.None;
        }

        if (cursor.Arrows(in kb))
        {
            this.FocusedButton = NoButton;
        }

        if (!kb.IsKeyPressed(Key.Enter) && !kb.IsKeyPressed(Key.KeypadEnter) && !kb.IsKeyPressed(Key.Space))
        {
            return ModsPageRequest.None;
        }

        return this.FocusedButton != NoButton ? ModsPageRequest.Close
            : cursor.Activate() ? ModsPageRequest.Changed
            : ModsPageRequest.None;
    }

    /// <summary>Draws the panel, the column frames, the rows, the scrollbars and the packs' own icons.</summary>
    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        SettingsModState state,
        float ox,
        float oy,
        Vector2? mouseScreenPos,
        ModPackIconCache? iconCache = null,
        IGraphicsDevice? device = null)
    {
        ArgumentNullException.ThrowIfNull(skin);
        _ = this.Packs(state, ox, oy);
        Vector2 pointer = mouseScreenPos ?? new Vector2(-1000f, -1000f);

        RectangleF frame = new(ox, oy, ModsPanelW, ModsPanelH);
        skin.DrawWindow(spriteBatch, in frame, UiPalette.BorderOuter);

        _available!.DrawHeaderPlate(spriteBatch, skin);
        _chosen!.DrawHeaderPlate(spriteBatch, skin);
        _available.DrawFrame(spriteBatch, skin);
        _chosen.DrawFrame(spriteBatch, skin);
        _available.DrawRows(spriteBatch, skin, pointer);
        _chosen.DrawRows(spriteBatch, skin, pointer);
        _available.DrawBar(spriteBatch, skin, pointer);
        _chosen.DrawBar(spriteBatch, skin, pointer);
        _available.DrawIcons(spriteBatch, iconCache, device);
        _chosen.DrawIcons(spriteBatch, iconCache, device);
    }

    /// <summary>Draws the emblems, the arrows, the locks, the badges and the ring of the focused row.</summary>
    public void DrawGeometry(
        GeometryBatch geometry,
        BitmapFont font,
        SettingsModState state,
        float ox,
        float oy,
        Vector2? mouseScreenPos,
        float time,
        ModPackIconCache? iconCache = null,
        IGraphicsDevice? device = null)
    {
        _ = this.Packs(state, ox, oy);
        Vector2 pointer = mouseScreenPos ?? new Vector2(-1000f, -1000f);
        _available!.DrawMarks(geometry, font, pointer, time, iconCache, device);
        _chosen!.DrawMarks(geometry, font, pointer, time, iconCache, device);
    }

    /// <summary>Draws the column headers, the packs' texts and what an empty column says.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, SettingsModState state, float ox, float oy)
    {
        _ = this.Packs(state, ox, oy);
        _available!.DrawHeader(spriteBatch, font);
        _chosen!.DrawHeader(spriteBatch, font);
        _available.DrawTexts(spriteBatch, font);
        _chosen.DrawTexts(spriteBatch, font);
    }

    private static RectangleF AvailableFrame(float ox, float oy) => new(ox + LeftColOffset, oy + ListOffsetY, ColW, ListH);

    private static RectangleF ChosenFrame(float ox, float oy) => new(ox + RightColOffset, oy + ListOffsetY, ColW, ListH);

    private static RectangleF EmblemRect(RectangleF column, int slot)
    {
        ModPackRowPainter painter = new(ModPackRowStyle.Window);
        ScrollRange range = new();
        range.Resize(ModPackList.VisibleRows, ModPackList.VisibleRows);
        _ = painter.Rows(in column, range).TryGetRect(slot, out RectangleF row);
        return painter.Emblem(in row);
    }

    // The page follows the state it is given, so the window can be handed another one; the columns follow the window.
    private ModPackList Packs(SettingsModState state, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!ReferenceEquals(_packs?.State, state))
        {
            _packs = new ModPackList(state);
            _cursor = new ModPackCursor(_packs);
            _available = new ModPackColumnPainter(_painter, ModPackColumnStyle.Window, _packs, _cursor, ModPackColumn.Available);
            _chosen = new ModPackColumnPainter(_painter, ModPackColumnStyle.Window, _packs, _cursor, ModPackColumn.Chosen);
        }

        _packs.Sync(string.Empty);
        RectangleF availableHeader = new(ox + LeftColOffset, oy + HeaderOffsetY, ColW, HeaderH);
        RectangleF chosenHeader = new(ox + RightColOffset, oy + HeaderOffsetY, ColW, HeaderH);
        _available!.Place(in availableHeader, AvailableFrame(ox, oy));
        _chosen!.Place(in chosenHeader, ChosenFrame(ox, oy));
        return _packs;
    }
}
