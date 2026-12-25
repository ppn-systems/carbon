// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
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

/// <summary>What a frame of keys asks of the Mods page.</summary>
internal enum ModsPageRequest : byte
{
    None,
    Changed,
    Close,
}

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

    private static readonly ColorRgba s_headerStripFill = new(14, 19, 29, 232);

    private readonly ModPackRowPainter _painter = new(ModPackRowStyle.Window);
    private readonly CachedText _availableHeader = new();
    private readonly CachedText _chosenHeader = new();
    private readonly UiScrollBar _availableBar = new();
    private readonly UiScrollBar _chosenBar = new();
    private ModPackList? _packs;
    private ModPackCursor? _cursor;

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
        ModPackList packs = this.Packs(state);
        _cursor!.Clear();
        this.FocusedButton = NoButton;

        if (this.Available(ox, oy, packs).TryHit(mousePos, out int index))
        {
            return packs.Enable(packs.Available[index].Id) ? SettingsModalAction.SettingChanged : SettingsModalAction.None;
        }

        UiRowList chosen = this.Chosen(ox, oy, packs);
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
        ModPackList packs = this.Packs(state);
        ScrollRange? column = AvailableFrame(ox, oy).Contains(mousePos) ? packs.AvailableRows
            : ChosenFrame(ox, oy).Contains(mousePos) ? packs.ChosenRows
            : null;
        return wheelDelta != 0 && column is not null && column.Step(wheelDelta > 0 ? 1 : -1);
    }

    /// <summary>Takes one frame of keys, and of the pointer on the scrollbars.</summary>
    public ModsPageRequest Update(in KeyboardSnapshot kb, Vector2 pointer, bool pressed, bool down, SettingsModState state, float ox, float oy)
    {
        ModPackList packs = this.Packs(state);
        ModPackCursor cursor = _cursor!;
        RectangleF availableTrack = Track(AvailableFrame(ox, oy));
        RectangleF chosenTrack = Track(ChosenFrame(ox, oy));
        _ = _availableBar.HandlePointer(in availableTrack, packs.AvailableRows, pointer, pressed, down);
        _ = _chosenBar.HandlePointer(in chosenTrack, packs.ChosenRows, pointer, pressed, down);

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

        if (kb.IsKeyPressed(Key.Left) || kb.IsKeyPressed(Key.Right))
        {
            cursor.Enter(kb.IsKeyPressed(Key.Left) ? ModPackColumn.Available : ModPackColumn.Chosen);
            this.FocusedButton = cursor.Column == ModPackColumn.None ? this.FocusedButton : NoButton;
        }

        if (kb.IsKeyPressed(Key.Up) || kb.IsKeyPressed(Key.Down))
        {
            cursor.Move(kb.IsKeyPressed(Key.Down) ? 1 : -1);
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
        ModPackList packs = this.Packs(state);
        Vector2 pointer = mouseScreenPos ?? new Vector2(-1000f, -1000f);

        RectangleF frame = new(ox, oy, ModsPanelW, ModsPanelH);
        skin.DrawWindow(spriteBatch, in frame, UiPalette.BorderOuter);

        RectangleF availableHeader = new(ox + LeftColOffset, oy + HeaderOffsetY, ColW, HeaderH);
        RectangleF chosenHeader = new(ox + RightColOffset, oy + HeaderOffsetY, ColW, HeaderH);
        skin.DrawInset(spriteBatch, in availableHeader, s_headerStripFill, UiPalette.BorderSubtle);
        skin.DrawInset(spriteBatch, in chosenHeader, s_headerStripFill, UiPalette.BorderSubtle);

        RectangleF availableFrame = AvailableFrame(ox, oy);
        RectangleF chosenFrame = ChosenFrame(ox, oy);
        skin.DrawInset(spriteBatch, in availableFrame, UiPalette.SlotFill, UiPalette.BorderSubtle);
        skin.DrawInset(spriteBatch, in chosenFrame, UiPalette.SlotFill, UiPalette.BorderSubtle);

        UiRowList available = this.Available(ox, oy, packs);
        UiRowList chosen = this.Chosen(ox, oy, packs);
        this.DrawRows(spriteBatch, skin, available, packs.Available, pointer);
        this.DrawRows(spriteBatch, skin, chosen, packs.Chosen, pointer);

        RectangleF availableTrack = Track(availableFrame);
        RectangleF chosenTrack = Track(chosenFrame);
        _availableBar.Draw(spriteBatch, skin, in availableTrack, packs.AvailableRows, pointer);
        _chosenBar.Draw(spriteBatch, skin, in chosenTrack, packs.ChosenRows, pointer);

        this.DrawIcons(spriteBatch, available, packs.Available, iconCache, device);
        this.DrawIcons(spriteBatch, chosen, packs.Chosen, iconCache, device);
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
        ModPackList packs = this.Packs(state);
        Vector2 pointer = mouseScreenPos ?? new Vector2(-1000f, -1000f);
        this.DrawMarks(geometry, font, this.Available(ox, oy, packs), packs.Available, pointer, time, iconCache, device);
        this.DrawMarks(geometry, font, this.Chosen(ox, oy, packs), packs.Chosen, pointer, time, iconCache, device);
    }

    /// <summary>Draws the column headers, the packs' texts and what an empty column says.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, SettingsModState state, float ox, float oy)
    {
        ModPackList packs = this.Packs(state);
        ColorRgba black = UiPalette.TextOutline;
        RectangleF availableHeader = new(ox + LeftColOffset, oy + HeaderOffsetY, ColW, HeaderH);
        RectangleF chosenHeader = new(ox + RightColOffset, oy + HeaderOffsetY, ColW, HeaderH);
        NineSliceUiSkin.DrawCenteredText(
            spriteBatch,
            font,
            _availableHeader.Format("settings.mods_available_header", new TextArg("count", packs.Available.Count)),
            in availableHeader,
            UiPalette.TextWarm,
            black,
            0.90f);
        NineSliceUiSkin.DrawCenteredText(
            spriteBatch,
            font,
            _chosenHeader.Format("settings.mods_selected_header", new TextArg("count", packs.Chosen.Count)),
            in chosenHeader,
            UiPalette.TextWarm,
            black,
            0.90f);

        if (packs.Available.Count == 0)
        {
            RectangleF empty = new(ox + LeftColOffset + 16f, oy + ListOffsetY + 20f, ColW - 32f, 52f);
            NineSliceUiSkin.DrawCenteredTruncatedText(
                spriteBatch, font, packs.AvailableEmptyText, in empty, empty.Width - 16f, UiPalette.TextMuted, black, 0.82f);
        }

        this.DrawRowTexts(spriteBatch, font, this.Available(ox, oy, packs), packs.Available);
        this.DrawRowTexts(spriteBatch, font, this.Chosen(ox, oy, packs), packs.Chosen);
    }

    private static RectangleF AvailableFrame(float ox, float oy) => new(ox + LeftColOffset, oy + ListOffsetY, ColW, ListH);

    private static RectangleF ChosenFrame(float ox, float oy) => new(ox + RightColOffset, oy + ListOffsetY, ColW, ListH);

    private static RectangleF Track(RectangleF column) => new(column.Right - 9f, column.Y + 6f, UiScrollBar.Width, column.Height - 12f);

    private static RectangleF EmblemRect(RectangleF column, int slot)
    {
        ModPackRowPainter painter = new(ModPackRowStyle.Window);
        ScrollRange range = new();
        range.Resize(ModPackList.VisibleRows, ModPackList.VisibleRows);
        _ = painter.Rows(in column, range).TryGetRect(slot, out RectangleF row);
        return painter.Emblem(in row);
    }

    // The page follows the state it is given, so the window can be handed another one.
    private ModPackList Packs(SettingsModState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!ReferenceEquals(_packs?.State, state))
        {
            _packs = new ModPackList(state);
            _cursor = new ModPackCursor(_packs);
        }

        _packs.Sync(string.Empty);
        return _packs;
    }

    private UiRowList Available(float ox, float oy, ModPackList packs)
    {
        RectangleF column = AvailableFrame(ox, oy);
        return _painter.Rows(in column, packs.AvailableRows);
    }

    private UiRowList Chosen(float ox, float oy, ModPackList packs)
    {
        RectangleF column = ChosenFrame(ox, oy);
        return _painter.Rows(in column, packs.ChosenRows);
    }

    private void DrawRows(SpriteBatch spriteBatch, NineSliceUiSkin skin, UiRowList rows, IReadOnlyList<ModPackRow> packs, Vector2 pointer)
    {
        for (int i = rows.Range.First; i < rows.Range.First + rows.Drawn; i++)
        {
            _ = rows.TryGetRect(i, out RectangleF row);
            _painter.DrawSkin(spriteBatch, skin, in row, packs[i], row.Contains(pointer), _cursor!.IsOn(packs[i]));
        }
    }

    private void DrawIcons(
        SpriteBatch spriteBatch, UiRowList rows, IReadOnlyList<ModPackRow> packs, ModPackIconCache? icons, IGraphicsDevice? device)
    {
        for (int i = rows.Range.First; i < rows.Range.First + rows.Drawn; i++)
        {
            _ = rows.TryGetRect(i, out RectangleF row);
            _painter.DrawIcon(spriteBatch, in row, packs[i], icons, device);
        }
    }

    private void DrawMarks(
        GeometryBatch geometry,
        BitmapFont font,
        UiRowList rows,
        IReadOnlyList<ModPackRow> packs,
        Vector2 pointer,
        float time,
        ModPackIconCache? icons,
        IGraphicsDevice? device)
    {
        for (int i = rows.Range.First; i < rows.Range.First + rows.Drawn; i++)
        {
            _ = rows.TryGetRect(i, out RectangleF row);
            bool focused = _cursor!.IsOn(packs[i]);
            _painter.DrawGeometry(geometry, font, in row, packs[i], _packs!, pointer, focused, icons, device);
            if (focused)
            {
                MenuButton.DrawFocusRing(geometry, in row, time);
            }
        }
    }

    private void DrawRowTexts(SpriteBatch spriteBatch, BitmapFont font, UiRowList rows, IReadOnlyList<ModPackRow> packs)
    {
        for (int i = rows.Range.First; i < rows.Range.First + rows.Drawn; i++)
        {
            _ = rows.TryGetRect(i, out RectangleF row);
            _painter.DrawText(spriteBatch, font, in row, packs[i]);
        }
    }
}
