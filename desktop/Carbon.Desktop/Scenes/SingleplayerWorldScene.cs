// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Full-width Minecraft-inspired Select World browser (ADR-064): top centered search bar, edge-to-edge middle
/// world list band with procedural world-seed emblems, and two spacious footer rows
/// (Play Selected / Create New World; Edit / Delete / Re-Create / Back).
/// </summary>
internal sealed class SingleplayerWorldScene : MenuScene
{
    private const int VisibleRows = 5;
    private const float RowPitch = 84f;
    private const float RowHeight = 74f;
    private const float ListWidth = 720f;
    private const float FooterWidth = 720f;
    private static readonly ColorRgba s_selectedRowFill = new(24, 31, 45, 248);
    private static readonly ColorRgba s_selectedBrassWash = new(212, 186, 130, 26);
    private static readonly ColorRgba s_selectedBrassGlow = new(245, 224, 172, 68);
    private static readonly ColorRgba s_modePillFill = new(22, 54, 44, 220);
    private static readonly ColorRgba s_modePillBorder = new(82, 152, 118, 195);
    private static readonly ColorRgba s_modePillText = new(166, 234, 194, 255);
    private static readonly ColorRgba s_playRestFill = new(28, 36, 52, 175);
    private static readonly ColorRgba s_playSelectedFill = new(38, 92, 66, 235);
    private static readonly ColorRgba s_timestampText = new(170, 184, 206, 235);
    private static readonly ColorRgba s_idText = new(148, 162, 184, 220);
    private static readonly ColorRgba s_seedText = new(138, 152, 176, 220);
    private static readonly ColorRgba s_titleShadow = new(4, 6, 12, 195);

    internal enum WorldScreenMode
    {
        List,
        Create,
        Edit,
    }

    private enum ListFocus
    {
        Search,
        List,
        Play,
        Create,
        Edit,
        Delete,
        Recreate,
        Back,
        ConfirmDelete,
        CancelDelete,
    }

    private static readonly ListFocus[] s_listRing =
    [
        ListFocus.Search, ListFocus.List, ListFocus.Play, ListFocus.Create,
        ListFocus.Edit, ListFocus.Delete, ListFocus.Recreate, ListFocus.Back,
    ];
    private static readonly ListFocus[] s_confirmRing = [ListFocus.ConfirmDelete, ListFocus.CancelDelete];

    private readonly List<LocalWorldEntry> _filteredWorlds = [];
    private readonly List<MenuButton> _rowButtons = [];
    private readonly WorldRowTextCache[] _rowTextCache = new WorldRowTextCache[VisibleRows];

    private readonly MenuTextField _searchField = new(
        string.Empty,
        GameText.Get("singleplayer.search_hint"),
        string.Empty,
        isPassword: false,
        maxLength: 48)
    {
        Icon = MenuFieldIcon.Globe,
    };

    private readonly MenuButton _playButton = new(GameText.Get("singleplayer.play"), MenuButtonStyle.Primary);
    private readonly MenuButton _createButton = new(GameText.Get("singleplayer.create"), MenuButtonStyle.Secondary);
    private readonly MenuButton _editButton = new(GameText.Get("singleplayer.edit"), MenuButtonStyle.Secondary);
    private readonly MenuButton _deleteButton = new(GameText.Get("singleplayer.delete"), MenuButtonStyle.Danger);
    private readonly MenuButton _recreateButton = new(GameText.Get("singleplayer.recreate"), MenuButtonStyle.Secondary);
    private readonly MenuButton _backButton = new(GameText.Get("login.back"), MenuButtonStyle.Secondary);
    private readonly MenuButton _confirmDeleteButton = new(GameText.Get("singleplayer.confirm_delete"), MenuButtonStyle.Danger);
    private readonly MenuButton _cancelDeleteButton = new(GameText.Get("singleplayer.cancel"), MenuButtonStyle.Secondary);

    private readonly LocalWorldForm _form = new();
    private IReadOnlyList<LocalWorldEntry> _allWorlds = [];
    private WorldScreenMode _mode = WorldScreenMode.List;
    private int _selectedIndex = -1;
    private int _scrollOffset;
    private bool _confirmingDelete;
    private ListFocus _focus = ListFocus.List;
    private string _lastQuery = string.Empty;
    private DoubleClickTracker _clicks;
    private LocalWorldEntry? _pendingLaunchWorld;
    private RectangleF _emptyBox;
    private RectangleF _scrollTrack;
    private RectangleF _scrollThumb;

    public SingleplayerWorldScene(MenuFlow flow)
        : base(nameof(SingleplayerWorldScene), flow, "singleplayer")
    {
        for (int i = 0; i < VisibleRows; i++)
        {
            _rowButtons.Add(new MenuButton(string.Empty));
        }

        this.ReloadWorlds();
    }

    /// <summary>Gets whether the scene is currently showing the Create New World form (tests).</summary>
    internal bool IsCreateMode => _mode == WorldScreenMode.Create;

    /// <summary>Gets whether the scene is currently showing Edit/Rename mode (tests).</summary>
    internal bool IsEditMode => _mode == WorldScreenMode.Edit;

    /// <summary>Gets the game mode chosen in the world form (tests).</summary>
    internal GameMode SelectedGameMode => _form.SelectedGameMode;

    /// <summary>Gets whether the scene is awaiting delete confirmation (tests).</summary>
    internal bool IsConfirmingDelete => _confirmingDelete;

    /// <summary>Gets the filtered worlds currently listed (tests).</summary>
    internal IReadOnlyList<LocalWorldEntry> Worlds => _filteredWorlds;

    /// <summary>Gets the search box widget (tests).</summary>
    internal MenuTextField SearchField => _searchField;

    /// <summary>Gets the world name field in Create/Edit mode (tests).</summary>
    internal MenuTextField NameField => _form.NameField;

    /// <summary>Gets the seed field in Create mode (tests).</summary>
    internal MenuTextField SeedField => _form.SeedField;

    internal RectangleF PlayButtonBounds => _playButton.Bounds;

    internal RectangleF DeleteButtonBounds => _deleteButton.Bounds;

    internal RectangleF ConfirmDeleteButtonBounds => _confirmDeleteButton.Bounds;

    /// <inheritdoc/>
    protected override bool UseFullWidthBandLayout => true;

    /// <inheritdoc/>
    protected override float BandTop => _mode == WorldScreenMode.List ? 104f : 76f;

    /// <inheritdoc/>
    protected override float BandBottom(int canvasHeight) => canvasHeight - 124f;

    /// <inheritdoc/>
    protected override string? Header => GameText.Get(_mode switch
    {
        WorldScreenMode.Create => "singleplayer.header.create",
        WorldScreenMode.Edit => "singleplayer.header.edit",
        WorldScreenMode.List or _ => "singleplayer.header",
    });

    /// <inheritdoc/>
    protected override string? FooterHint => null;

    private bool Busy => _pendingLaunchWorld is not null;

    /// <summary>
    /// Converts user-supplied seed text into a deterministic <see cref="ulong"/> seed, or generates a random seed
    /// when left blank (ADR-064).
    /// </summary>
    internal static ulong ResolveSeed(string? rawSeed) => WorldSeed.Resolve(rawSeed);

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        base.Enter(context);
        this.AttachSounds(
            _playButton,
            _createButton,
            _editButton,
            _deleteButton,
            _recreateButton,
            _backButton,
            _confirmDeleteButton,
            _cancelDeleteButton,
            _form.ConfirmButton,
            _form.CancelButton);
        foreach (MenuButton row in _rowButtons)
        {
            this.AttachSounds(row);
        }

        this.ReloadWorlds();
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height)
    {
        float bandTop = this.BandTop;
        float bandBottom = this.BandBottom(height);
        if (_mode != WorldScreenMode.List)
        {
            _searchField.Bounds = default;
            _scrollTrack = default;
            _scrollThumb = default;
            return _form.Layout(width, bandTop, bandBottom);
        }

        float searchW = 480f;
        _searchField.Bounds = new RectangleF(MathF.Floor((width - searchW) * 0.5f), 54f, searchW, 38f);

        float listX = MathF.Floor((width - ListWidth) * 0.5f);
        float startY = bandTop + 14f;
        if (_filteredWorlds.Count == 0)
        {
            _emptyBox = new RectangleF(listX, startY, ListWidth, RowHeight);
            for (int i = 0; i < _rowButtons.Count; i++)
            {
                _rowButtons[i].Bounds = default;
            }

            _scrollTrack = default;
            _scrollThumb = default;
        }
        else
        {
            _emptyBox = default;
            int visibleCount = Math.Min(VisibleRows, Math.Max(0, _filteredWorlds.Count - _scrollOffset));
            for (int i = 0; i < VisibleRows; i++)
            {
                if (i < visibleCount)
                {
                    _rowButtons[i].Bounds = new RectangleF(listX, startY + (i * RowPitch), ListWidth, RowHeight);
                    _rowButtons[i].Style = MenuButtonStyle.Secondary;
                    _rowButtons[i].IsFocused = false;
                }
                else
                {
                    _rowButtons[i].Bounds = default;
                }
            }

            float trackH = (VisibleRows * RowPitch) - (RowPitch - RowHeight);
            MenuListScrollbar.ComputeGeometry(listX + ListWidth + 10f, startY, trackH, _filteredWorlds.Count, VisibleRows, _scrollOffset, out _scrollTrack, out _scrollThumb);
        }

        float footerX = MathF.Floor((width - FooterWidth) * 0.5f);
        float row1Y = bandBottom + 10f;
        float row2Y = bandBottom + 52f;
        float topHalfW = MathF.Floor((FooterWidth - 12f) * 0.5f);
        _playButton.Bounds = new RectangleF(footerX, row1Y, topHalfW, 36f);
        _createButton.Bounds = new RectangleF(footerX + topHalfW + 12f, row1Y, FooterWidth - topHalfW - 12f, 36f);

        float qW = MathF.Floor((FooterWidth - 36f) * 0.25f);
        _editButton.Bounds = new RectangleF(footerX, row2Y, qW, 34f);
        _deleteButton.Bounds = new RectangleF(footerX + qW + 12f, row2Y, qW, 34f);
        _recreateButton.Bounds = new RectangleF(footerX + ((qW + 12f) * 2f), row2Y, qW, 34f);
        _backButton.Bounds = new RectangleF(footerX + ((qW + 12f) * 3f), row2Y, FooterWidth - ((qW + 12f) * 3f), 34f);
        // Cancel covers the Delete button, so the second click of a double click deletes nothing.
        _cancelDeleteButton.Bounds = _playButton.Bounds with { Y = row2Y, Height = 34f };
        _confirmDeleteButton.Bounds = _createButton.Bounds with { Y = row2Y, Height = 34f };

        return new RectangleF(listX, bandTop, ListWidth, _backButton.Bounds.Bottom - bandTop);
    }

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        if (_pendingLaunchWorld is { } queuedWorld)
        {
            _pendingLaunchWorld = null;
            ChangeTo(context, () => new WorldLoadingScene(this.Flow, queuedWorld));
            return;
        }

        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        bool busy = this.Busy;
        bool leftDown = mouse.IsButtonDown(MouseButton.Left);
        bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);
        Vector2 mousePos = this.PointerPosition(in mouse);

        if (_mode != WorldScreenMode.List)
        {
            switch (_form.Update(kb, mousePos, leftDown, leftPressed, dt, busy))
            {
                case LocalWorldForm.FormAction.Cancel:
                    this.CloseForm();
                    break;
                case LocalWorldForm.FormAction.Submit:
                    this.SubmitCreateWorld(context);
                    break;
                case LocalWorldForm.FormAction.None:
                default:
                    break;
            }

            return;
        }

        if (kb.IsKeyPressed(Key.Escape) && !busy)
        {
            if (_confirmingDelete)
            {
                this.CancelDelete();
                return;
            }

            ChangeTo(context, () => new StartScene(this.Flow));
            return;
        }

        if (!busy && leftPressed)
        {
            _searchField.IsFocused = _searchField.Bounds.Contains(mousePos);
        }

        bool tab = !busy && kb.IsKeyPressed(Key.Tab);
        this.SyncSearchFocus();
        if (tab)
        {
            this.MoveFocus(reverse: kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight));
        }

        bool enter = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        bool activate = !busy && !tab && (enter || kb.IsKeyPressed(Key.Space));
        _searchField.Update(dt, mousePos, leftPressed: false);
        if (!string.Equals(_lastQuery, _searchField.Text, StringComparison.Ordinal))
        {
            _lastQuery = _searchField.Text;
            this.ApplyFilter();
        }

        if (!busy && _filteredWorlds.Count > VisibleRows && Math.Abs(mouse.ScrollDelta.Y) > 0.01f)
        {
            _scrollOffset = MenuListScrollbar.StepWheel(mouse.ScrollDelta.Y, _filteredWorlds.Count, VisibleRows, _scrollOffset);
        }

        if (!busy && !_confirmingDelete && _filteredWorlds.Count > 0 && !_searchField.IsFocused)
        {
            if (kb.IsKeyPressed(Key.Down))
            {
                _selectedIndex = (_selectedIndex + 1) % _filteredWorlds.Count;
                _focus = ListFocus.List;
                this.EnsureSelectedVisible();
            }
            else if (kb.IsKeyPressed(Key.Up))
            {
                _selectedIndex = (_selectedIndex - 1 + _filteredWorlds.Count) % _filteredWorlds.Count;
                _focus = ListFocus.List;
                this.EnsureSelectedVisible();
            }
        }

        int visibleCount = Math.Min(VisibleRows, Math.Max(0, _filteredWorlds.Count - _scrollOffset));
        for (int i = 0; i < visibleCount; i++)
        {
            int worldIdx = _scrollOffset + i;
            _rowButtons[i].IsEnabled = !busy && !_confirmingDelete;
            _rowButtons[i].IsFocused = false;
            if (_rowButtons[i].Update(mousePos, leftDown, leftPressed, dt))
            {
                bool wasSelected = _selectedIndex == worldIdx;
                bool clickedPlay = wasSelected && mousePos.X >= _rowButtons[i].Bounds.Right - 48f;
                bool isDoubleClick = _clicks.Click(worldIdx, this.Elapsed);
                _selectedIndex = worldIdx;
                _focus = ListFocus.List;
                if (isDoubleClick || clickedPlay)
                {
                    this.BeginLaunch(context, _filteredWorlds[worldIdx]);
                    return;
                }
            }
        }

        if (_confirmingDelete)
        {
            _playButton.IsEnabled = false;
            _createButton.IsEnabled = false;
            _confirmDeleteButton.IsEnabled = !busy;
            _cancelDeleteButton.IsEnabled = !busy;
            _confirmDeleteButton.IsFocused = _focus == ListFocus.ConfirmDelete;
            _cancelDeleteButton.IsFocused = _focus == ListFocus.CancelDelete;
            if (this.Pressed(_cancelDeleteButton, ListFocus.CancelDelete, activate, mousePos, leftDown, leftPressed, dt))
            {
                this.CancelDelete();
            }
            else if (this.Pressed(_confirmDeleteButton, ListFocus.ConfirmDelete, activate, mousePos, leftDown, leftPressed, dt) &&
                     _selectedIndex >= 0 && _selectedIndex < _filteredWorlds.Count)
            {
                this.DeleteWorld(_filteredWorlds[_selectedIndex].Id);
            }

            return;
        }

        bool hasSelection = _selectedIndex >= 0 && _selectedIndex < _filteredWorlds.Count;
        _playButton.IsEnabled = !busy && hasSelection;
        _playButton.IsBusy = busy;
        _createButton.IsEnabled = !busy;
        _editButton.IsEnabled = !busy && hasSelection;
        _deleteButton.IsEnabled = !busy && hasSelection;
        _recreateButton.IsEnabled = !busy && hasSelection;
        _backButton.IsEnabled = !busy;
        _playButton.IsFocused = _focus == ListFocus.Play;
        _createButton.IsFocused = _focus == ListFocus.Create;
        _editButton.IsFocused = _focus == ListFocus.Edit;
        _deleteButton.IsFocused = _focus == ListFocus.Delete;
        _recreateButton.IsFocused = _focus == ListFocus.Recreate;
        _backButton.IsFocused = _focus == ListFocus.Back;

        if (this.Pressed(_backButton, ListFocus.Back, activate, mousePos, leftDown, leftPressed, dt))
        {
            ChangeTo(context, () => new StartScene(this.Flow));
            return;
        }

        if (this.Pressed(_createButton, ListFocus.Create, activate, mousePos, leftDown, leftPressed, dt))
        {
            this.OpenCreateMode();
            return;
        }

        if (this.Pressed(_editButton, ListFocus.Edit, activate, mousePos, leftDown, leftPressed, dt) && hasSelection)
        {
            this.OpenEditMode(_filteredWorlds[_selectedIndex]);
            return;
        }

        if (this.Pressed(_recreateButton, ListFocus.Recreate, activate, mousePos, leftDown, leftPressed, dt) && hasSelection)
        {
            this.OpenRecreateMode(_filteredWorlds[_selectedIndex]);
            return;
        }

        if (this.Pressed(_deleteButton, ListFocus.Delete, activate, mousePos, leftDown, leftPressed, dt) && hasSelection)
        {
            _confirmingDelete = true;
            _focus = ListFocus.CancelDelete;
            this.SetStatus(GameText.Format("singleplayer.status.confirm_delete", new TextArg("name", _filteredWorlds[_selectedIndex].Name)), isError: true);
            return;
        }

        bool playPressed = this.Pressed(_playButton, ListFocus.Play, activate, mousePos, leftDown, leftPressed, dt);
        bool enterOnList = enter && !tab && _focus == ListFocus.List;
        if (!busy && (playPressed || enterOnList))
        {
            if (hasSelection)
            {
                this.BeginLaunch(context, _filteredWorlds[_selectedIndex]);
            }
            else if (_filteredWorlds.Count == 0 && enterOnList)
            {
                this.OpenCreateMode();
            }
        }
    }

    // A click or Enter/Space on the focused button; the button is updated either way, so its animation runs.
    private bool Pressed(MenuButton button, ListFocus focus, bool activate, Vector2 mousePos, bool leftDown, bool leftPressed, float dt)
    {
        bool clicked = button.Update(mousePos, leftDown, leftPressed, dt);
        return clicked || (activate && button.IsEnabled && _focus == focus);
    }

    // The search box takes the focus by a click too, so it is followed rather than only set.
    private void SyncSearchFocus()
    {
        if (_confirmingDelete)
        {
            _searchField.IsFocused = false;
        }
        else if (_searchField.IsFocused)
        {
            _focus = ListFocus.Search;
        }
        else if (_focus == ListFocus.Search)
        {
            _focus = ListFocus.List;
        }
    }

    private void MoveFocus(bool reverse)
    {
        bool hasSelection = _selectedIndex >= 0 && _selectedIndex < _filteredWorlds.Count;
        ListFocus[] ring = _confirmingDelete ? s_confirmRing : s_listRing;
        do
        {
            _focus = FocusRing.Next(ring, _focus, reverse);
        }
        while (!hasSelection && _focus is ListFocus.Play or ListFocus.Edit or ListFocus.Delete or ListFocus.Recreate);

        _searchField.IsFocused = _focus == ListFocus.Search;
    }

    private void CancelDelete()
    {
        _confirmingDelete = false;
        _focus = ListFocus.List;
        this.SetStatus(string.Empty, isError: false);
    }

    /// <summary>Opens the Create New World view (tests &amp; UI).</summary>
    internal void OpenCreateMode()
    {
        _form.OpenCreate();
        this.ShowForm(WorldScreenMode.Create);
    }

    /// <summary>Opens Create New World pre-filled with the selected world's name copy and seed (tests &amp; UI).</summary>
    internal void OpenRecreateMode(LocalWorldEntry source)
    {
        _form.OpenRecreate(source);
        this.ShowForm(WorldScreenMode.Create);
    }

    /// <summary>Gets or sets the active Allow Cheats toggle state (tests &amp; UI).</summary>
    internal bool AllowCheatsChecked
    {
        get => _form.AllowCheatsChecked;
        set => _form.AllowCheatsChecked = value;
    }

    /// <summary>Opens Rename World mode for <paramref name="world"/> (tests &amp; UI).</summary>
    internal void OpenEditMode(LocalWorldEntry world)
    {
        _form.OpenEdit(world);
        this.ShowForm(WorldScreenMode.Edit);
    }

    private void ShowForm(WorldScreenMode mode)
    {
        _mode = mode;
        _confirmingDelete = false;
        this.SetStatus(string.Empty, isError: false);
    }

    private void CloseForm()
    {
        _form.Close();
        _mode = WorldScreenMode.List;
        _focus = ListFocus.List;
        this.SetStatus(string.Empty, isError: false);
    }

    /// <summary>Submits the active Create or Edit form (tests &amp; UI).</summary>
    internal void SubmitCreateWorld() => this.SubmitCreateWorld(context: null);

    private void SubmitCreateWorld(SceneContext? context)
    {
        LocalWorldEntry world;
        bool created;
        try
        {
            (world, created) = _form.Submit(this.Flow.Worlds);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The form stays, so nothing typed is lost.
            Console.Error.WriteLine($"[Worlds] Could not write the world: {ex.Message}");
            this.SetStatus(GameText.Get("singleplayer.status.save_failed"), isError: true);
            return;
        }

        _form.Close();
        _mode = WorldScreenMode.List;
        if (created)
        {
            _searchField.Text = string.Empty;
            _lastQuery = string.Empty;
        }

        // Cleared before the list is read, so a folder that cannot be read stays reported.
        this.SetStatus(string.Empty, isError: false);
        this.ReloadWorlds(selectId: world.Id);
        if (!created)
        {
            return;
        }

        this.BeginLaunch(context, world);
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (_mode != WorldScreenMode.List)
        {
            _form.DrawSkins(spriteBatch, skin);
            return;
        }

        _searchField.DrawSkin(spriteBatch, skin);
        if (_filteredWorlds.Count == 0)
        {
            skin.DrawInset(spriteBatch, in _emptyBox, UiPalette.SlotFill, UiPalette.BorderSubtle);
        }
        else
        {
            int visibleCount = Math.Min(VisibleRows, _filteredWorlds.Count - _scrollOffset);
            for (int i = 0; i < visibleCount; i++)
            {
                int worldIdx = _scrollOffset + i;
                bool selected = worldIdx == _selectedIndex;
                MenuButton row = _rowButtons[i];
                RectangleF b = RowContentBounds(row);
                ColorRgba fill = selected
                    ? s_selectedRowFill
                    : MenuPalette.Lerp(UiPalette.CardFill, UiPalette.SlotHoverFill, row.HotAmount);
                ColorRgba border = selected
                    ? UiPalette.BorderActive
                    : MenuPalette.Lerp(UiPalette.BorderSubtle, MenuPalette.HoverBorder, row.HotAmount);
                skin.DrawButton(spriteBatch, in b, fill, border);
            }
        }

        _playButton.DrawSkin(spriteBatch, skin);
        _createButton.DrawSkin(spriteBatch, skin);
        if (_confirmingDelete)
        {
            _confirmDeleteButton.DrawSkin(spriteBatch, skin);
            _cancelDeleteButton.DrawSkin(spriteBatch, skin);
        }
        else
        {
            _editButton.DrawSkin(spriteBatch, skin);
            _deleteButton.DrawSkin(spriteBatch, skin);
            _recreateButton.DrawSkin(spriteBatch, skin);
            _backButton.DrawSkin(spriteBatch, skin);
        }
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        if (_mode != WorldScreenMode.List)
        {
            _form.DrawGeometry(geometry, font);
            return;
        }

        _searchField.DrawCursorGeometry(geometry, font);
        BitmapFont captionFont = this.Flow.Ui.FontSet?.Caption ?? font;
        int visibleCount = Math.Min(VisibleRows, _filteredWorlds.Count - _scrollOffset);
        for (int i = 0; i < visibleCount; i++)
        {
            int worldIdx = _scrollOffset + i;
            bool selected = worldIdx == _selectedIndex;
            LocalWorldEntry world = _filteredWorlds[worldIdx];
            ref WorldRowTextCache cache = ref this.EnsureRowTextCache(i, world);
            MenuButton row = _rowButtons[i];
            RectangleF b = RowContentBounds(row);

            if (selected)
            {
                float washW = b.Width * 0.58f;
                Vector2 tl = new(b.X + 4f, b.Y + 4f);
                Vector2 tr = new(b.X + 4f + washW, b.Y + 4f);
                Vector2 br = new(b.X + 4f + washW, b.Bottom - 4f);
                Vector2 bl = new(b.X + 4f, b.Bottom - 4f);
                ColorRgba clearBrass = s_selectedBrassWash.WithAlpha(0);
                geometry.FillTriangle(tl, tr, br, s_selectedBrassWash, clearBrass, clearBrass);
                geometry.FillTriangle(tl, br, bl, s_selectedBrassWash, clearBrass, s_selectedBrassWash);
                geometry.FillRectangle(new RectangleF(b.X + 3f, b.Y + 4f, 3.5f, b.Height - 8f), UiPalette.BorderActive);
                geometry.FillRectangle(new RectangleF(b.X + 10f, b.Y + 3f, b.Width - 20f, 1.5f), s_selectedBrassGlow);
            }
            else
            {
                float bevel = 0.05f + (0.08f * row.HotAmount);
                geometry.FillRectangle(new RectangleF(b.X + 10f, b.Y + 3f, b.Width - 20f, 1.5f), ColorRgba.White.WithAlphaFactor(bevel));
            }

            RectangleF thumb = new(b.X + 14f, b.Y + 9f, 56f, 56f);
            MenuEmblems.DrawWorldEmblem(geometry, in thumb, world.Seed, selected);

            float textX = b.X + 82f;
            float modeW = captionFont.MeasureString(cache.ModeText, TextLayoutOptions.Default, 1f).Width;
            float pillW = MathF.Min(modeW + 14f, b.Width - 150f);
            RectangleF modePill = new(textX, b.Y + 33f, pillW, 18f);
            geometry.FillRectangle(in modePill, s_modePillFill);
            geometry.DrawRectangle(in modePill, s_modePillBorder, 1f);

            Vector2 playCenter = new(b.Right - 28f, b.Y + (b.Height * 0.5f));
            ColorRgba playFill = selected ? s_playSelectedFill : s_playRestFill;
            ColorRgba playRing = selected ? UiPalette.ConfirmBorder : MenuPalette.Lerp(UiPalette.BorderSubtle, UiPalette.BorderOuter, row.HotAmount);
            ColorRgba arrowColor = selected ? UiPalette.TextPrimary : MenuPalette.Lerp(UiPalette.TextMuted, UiPalette.TextPrimary, row.HotAmount);
            geometry.FillCircle(playCenter, 14f, playFill, segments: 20);
            geometry.DrawCircle(playCenter, 14f, playRing, segments: 20, thickness: 1.5f);
            geometry.FillTriangle(
                playCenter + new Vector2(-4f, -5.5f),
                playCenter + new Vector2(6f, 0f),
                playCenter + new Vector2(-4f, 5.5f),
                arrowColor);
        }

        int focusedRow = _selectedIndex - _scrollOffset;
        if (_focus == ListFocus.List && !_confirmingDelete && focusedRow >= 0 && focusedRow < visibleCount)
        {
            RectangleF focused = RowContentBounds(_rowButtons[focusedRow]);
            MenuButton.DrawFocusRing(geometry, in focused, this.Elapsed);
        }

        if (_scrollTrack.Height > 0f)
        {
            geometry.FillRectangle(in _scrollTrack, MenuPalette.MeterTrack);
            geometry.FillRectangle(in _scrollThumb, UiPalette.BorderActive);
        }

        _playButton.DrawOverlay(geometry);
        _createButton.DrawOverlay(geometry);
        if (_confirmingDelete)
        {
            _confirmDeleteButton.DrawOverlay(geometry);
            _cancelDeleteButton.DrawOverlay(geometry);
        }
        else
        {
            _editButton.DrawOverlay(geometry);
            _deleteButton.DrawOverlay(geometry);
            _recreateButton.DrawOverlay(geometry);
            _backButton.DrawOverlay(geometry);
        }
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        ColorRgba black = UiPalette.TextOutline;
        if (_mode != WorldScreenMode.List)
        {
            _form.DrawTexts(spriteBatch, font);
            return;
        }

        _searchField.DrawText(spriteBatch, font);
        if (_filteredWorlds.Count == 0)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("singleplayer.empty"), in _emptyBox, UiPalette.TextMuted, black, 1f);
        }
        else
        {
            BitmapFont titleFont = this.Flow.Ui.FontSet?.Ui ?? font;
            BitmapFont captionFont = this.Flow.Ui.FontSet?.Caption ?? font;
            int visibleCount = Math.Min(VisibleRows, _filteredWorlds.Count - _scrollOffset);
            for (int i = 0; i < visibleCount; i++)
            {
                int worldIdx = _scrollOffset + i;
                LocalWorldEntry world = _filteredWorlds[worldIdx];
                RectangleF b = RowContentBounds(_rowButtons[i]);
                float textX = b.X + 82f;
                float rightEdge = b.Right - 54f;
                bool selected = worldIdx == _selectedIndex;
                ref WorldRowTextCache cache = ref this.EnsureRowTextCache(i, world);

                float playedW = captionFont.MeasureString(cache.PlayedText, TextLayoutOptions.Default, 1f).Width;
                float playedX = MathF.Max(textX + 90f, rightEdge - playedW);
                spriteBatch.DrawString(captionFont, cache.PlayedText, new Vector2(playedX, b.Y + 11f), TextLayoutOptions.Default, s_timestampText, 1f);

                float titleMaxW = MathF.Max(40f, playedX - textX - 12f);
                DrawTruncatedCleanString(spriteBatch, titleFont, world.Name, new Vector2(textX, b.Y + 9f), titleMaxW, selected ? UiPalette.TextWarm : UiPalette.TextPrimary, s_titleShadow);

                float modeW = captionFont.MeasureString(cache.ModeText, TextLayoutOptions.Default, 1f).Width;
                float pillW = MathF.Min(modeW + 14f, b.Width - 150f);
                DrawTruncatedCleanString(spriteBatch, captionFont, cache.ModeText, new Vector2(textX + 7f, b.Y + 35f), pillW - 14f, s_modePillText);

                float idX = textX + pillW + 10f;
                DrawTruncatedCleanString(spriteBatch, captionFont, world.Id, new Vector2(idX, b.Y + 35f), rightEdge - idX, s_idText);

                DrawTruncatedCleanString(spriteBatch, captionFont, cache.SeedLine, new Vector2(textX, b.Y + 54f), rightEdge - textX, s_seedText);
            }
        }

        _playButton.DrawText(spriteBatch, font);
        _createButton.DrawText(spriteBatch, font);
        if (_confirmingDelete)
        {
            _confirmDeleteButton.DrawText(spriteBatch, font);
            _cancelDeleteButton.DrawText(spriteBatch, font);
        }
        else
        {
            _editButton.DrawText(spriteBatch, font);
            _deleteButton.DrawText(spriteBatch, font);
            _recreateButton.DrawText(spriteBatch, font);
            _backButton.DrawText(spriteBatch, font);
        }
    }

    /// <inheritdoc/>
    protected override void OnCharacter(char ch)
    {
        if (this.Busy)
        {
            return;
        }

        if (_mode == WorldScreenMode.List)
        {
            _ = _searchField.AppendChar(ch);
            return;
        }

        _form.AppendChar(ch);
    }

    /// <inheritdoc/>
    protected override void OnBackspace()
    {
        if (this.Busy)
        {
            return;
        }

        if (_mode == WorldScreenMode.List)
        {
            _searchField.Backspace();
            return;
        }

        _form.Backspace();
    }

    private void ReloadWorlds(string? selectId = null)
    {
        try
        {
            _allWorlds = this.Flow.Worlds.List();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Worlds] Could not read the worlds folder: {ex.Message}");
            _allWorlds = [];
            this.SetStatus(GameText.Get("singleplayer.status.read_failed"), isError: true);
        }

        this.ApplyFilter(selectId);
    }

    private void DeleteWorld(string id)
    {
        _confirmingDelete = false;
        _focus = ListFocus.List;
        try
        {
            _ = this.Flow.Worlds.Delete(id);
            this.SetStatus(GameText.Get("singleplayer.status.deleted"), isError: false);
        }
        catch (LocalWorldInUseException)
        {
            this.SetStatus(GameText.Get("singleplayer.error.world_open"), isError: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Worlds] Could not delete the world: {ex.Message}");
            this.SetStatus(GameText.Get("singleplayer.status.delete_failed"), isError: true);
        }

        // Shows what is left, whether or not all of it went.
        this.ReloadWorlds();
    }

    private void ApplyFilter(string? selectId = null)
    {
        string? priorId = selectId ?? (_selectedIndex >= 0 && _selectedIndex < _filteredWorlds.Count ? _filteredWorlds[_selectedIndex].Id : null);
        _filteredWorlds.Clear();
        string query = _searchField.Text.Trim();
        for (int i = 0; i < _allWorlds.Count; i++)
        {
            LocalWorldEntry w = _allWorlds[i];
            if (query.Length == 0 ||
                w.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                w.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                w.Seed.ToString(CultureInfo.InvariantCulture).Contains(query, StringComparison.Ordinal))
            {
                _filteredWorlds.Add(w);
            }
        }

        _selectedIndex = _filteredWorlds.Count > 0 ? 0 : -1;
        if (priorId is not null)
        {
            for (int i = 0; i < _filteredWorlds.Count; i++)
            {
                if (string.Equals(_filteredWorlds[i].Id, priorId, StringComparison.Ordinal))
                {
                    _selectedIndex = i;
                    break;
                }
            }
        }

        _scrollOffset = 0;
        this.EnsureSelectedVisible();
    }

    private void EnsureSelectedVisible() =>
        _scrollOffset = MenuListScrollbar.EnsureVisible(_selectedIndex, _filteredWorlds.Count, VisibleRows, _scrollOffset);

    private void BeginLaunch(SceneContext? context, LocalWorldEntry world)
    {
        if (context is not null)
        {
            ChangeTo(context, () => new WorldLoadingScene(this.Flow, world));
            return;
        }

        _pendingLaunchWorld = world;
    }

    private static RectangleF RowContentBounds(MenuButton row)
    {
        RectangleF b = row.Bounds;
        return new RectangleF(b.X, b.Y + MathF.Round(row.PressAmount), b.Width, b.Height);
    }

    private ref WorldRowTextCache EnsureRowTextCache(int slot, LocalWorldEntry world)
    {
        int localeVersion = GameText.Current.Version;
        ref WorldRowTextCache cache = ref _rowTextCache[slot];
        if (!string.Equals(cache.WorldId, world.Id, StringComparison.Ordinal) ||
            cache.LastPlayedUtc != world.LastPlayedUtc ||
            cache.Seed != world.Seed ||
            cache.DefaultGameMode != world.DefaultGameMode ||
            cache.LocaleVersion != localeVersion)
        {
            cache.WorldId = world.Id;
            cache.LastPlayedUtc = world.LastPlayedUtc;
            cache.Seed = world.Seed;
            cache.DefaultGameMode = world.DefaultGameMode;
            cache.LocaleVersion = localeVersion;
            cache.PlayedText = world.LastPlayedUtc.ToLocalTime().ToString(GameText.Get("singleplayer.date_format"), CultureInfo.InvariantCulture);
            cache.ModeText = GameText.Get(world.DefaultGameMode == GameMode.Creative ? "singleplayer.mode_creative" : "singleplayer.mode_survival");
            cache.SeedLine = GameText.Format("singleplayer.seed_line", new TextArg("seed", world.Seed.ToString(CultureInfo.InvariantCulture)));
        }

        return ref cache;
    }

    private static void DrawTruncatedCleanString(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        Vector2 position,
        float maxWidth,
        ColorRgba color,
        ColorRgba? dropShadow = null)
    {
        if (text.IsEmpty || maxWidth <= 8f)
        {
            return;
        }

        int capacity = text.Length + 2;
        char[]? rented = null;
        Span<char> scratch = capacity <= 256
            ? stackalloc char[256]
            : (rented = System.Buffers.ArrayPool<char>.Shared.Rent(capacity));
        try
        {
            ReadOnlySpan<char> fitted = NineSliceUiSkin.TruncateToWidth(font, text, maxWidth, scratch, out _, 1f);
            if (fitted.IsEmpty)
            {
                return;
            }

            if (dropShadow is { } shadow)
            {
                spriteBatch.DrawString(font, fitted, position + Vector2.One, TextLayoutOptions.Default, shadow, 1f);
            }

            spriteBatch.DrawString(font, fitted, position, TextLayoutOptions.Default, color, 1f);
        }
        finally
        {
            if (rented is not null)
            {
                System.Buffers.ArrayPool<char>.Shared.Return(rented);
            }
        }
    }

    private struct WorldRowTextCache
    {
        public string? WorldId;
        public DateTimeOffset LastPlayedUtc;
        public ulong Seed;
        public GameMode DefaultGameMode;
        public int LocaleVersion;
        public string PlayedText;
        public string ModeText;
        public string SeedLine;
    }
}
