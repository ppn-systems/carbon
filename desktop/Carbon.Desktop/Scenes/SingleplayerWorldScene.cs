// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
    private const float DoubleClickSeconds = 0.40f;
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

    private readonly MenuButton _playButton = new(GameText.Get("singleplayer.play"), MenuButtonStyle.SecondaryEmerald);
    private readonly MenuButton _createButton = new(GameText.Get("singleplayer.create"), MenuButtonStyle.PrimaryGold);
    private readonly MenuButton _editButton = new(GameText.Get("singleplayer.edit"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _deleteButton = new(GameText.Get("singleplayer.delete"), MenuButtonStyle.DangerRed);
    private readonly MenuButton _recreateButton = new(GameText.Get("singleplayer.recreate"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _backButton = new(GameText.Get("login.back"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _confirmDeleteButton = new(GameText.Get("singleplayer.confirm_delete"), MenuButtonStyle.DangerRed);
    private readonly MenuButton _cancelDeleteButton = new(GameText.Get("singleplayer.cancel"), MenuButtonStyle.NeutralSlate);

    private readonly MenuTextField _nameField = new(
        GameText.Get("singleplayer.field.name"),
        GameText.Get("singleplayer.hint.name"),
        GameText.Get("singleplayer.default_name"),
        isPassword: false,
        maxLength: LocalWorldEntry.MaxNameLength);
    private readonly MenuTextField _seedField = new(
        GameText.Get("singleplayer.field.seed"),
        GameText.Get("singleplayer.hint.seed"),
        string.Empty,
        isPassword: false,
        maxLength: 32);
    private readonly MenuPicker _gameModePicker = new(2);
    private readonly MenuCheckbox _allowCheatsCheckbox = new(GameText.Get("singleplayer.field.allow_cheats"))
    {
        Note = GameText.Get("singleplayer.hint.allow_cheats"),
    };
    private readonly MenuButton _formConfirmButton = new(GameText.Get("singleplayer.create_play"), MenuButtonStyle.SecondaryEmerald);
    private readonly MenuButton _formCancelButton = new(GameText.Get("singleplayer.cancel"), MenuButtonStyle.NeutralSlate);

    private IReadOnlyList<LocalWorldEntry> _allWorlds = [];
    private WorldScreenMode _mode = WorldScreenMode.List;
    private LocalWorldEntry? _editingWorld;
    private int _selectedIndex = -1;
    private int _scrollOffset;
    private bool _confirmingDelete;
    private int _formFieldFocus;
    private string _lastQuery = string.Empty;
    private int _lastClickedIndex = -1;
    private float _lastClickTime = -10f;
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

    /// <summary>Gets whether the Game Mode picker can currently be changed (locked in Edit mode unless Allow Cheats is checked).</summary>
    internal bool IsGameModePickerEnabled => _gameModePicker.IsEnabled;

    /// <summary>Gets or sets the chosen world <see cref="GameMode"/> (ignored in Edit mode when Allow Cheats is unchecked).</summary>
    internal GameMode SelectedGameMode
    {
        get => _gameModePicker.Index == 1 ? GameMode.Creative : GameMode.Survival;
        set
        {
            if (_mode == WorldScreenMode.Edit && !_allowCheatsCheckbox.IsChecked)
            {
                return;
            }

            _gameModePicker.Index = value == GameMode.Creative ? 1 : 0;
            this.RefreshGameModePickerText();
        }
    }

    /// <summary>Gets whether the scene is awaiting delete confirmation (tests).</summary>
    internal bool IsConfirmingDelete => _confirmingDelete;

    /// <summary>Gets the filtered worlds currently listed (tests).</summary>
    internal IReadOnlyList<LocalWorldEntry> Worlds => _filteredWorlds;

    /// <summary>Gets the search box widget (tests).</summary>
    internal MenuTextField SearchField => _searchField;

    /// <summary>Gets the world name field in Create/Edit mode (tests).</summary>
    internal MenuTextField NameField => _nameField;

    /// <summary>Gets the seed field in Create mode (tests).</summary>
    internal MenuTextField SeedField => _seedField;

    /// <summary>Gets the currently selected world index in <see cref="Worlds"/>, or -1 (tests).</summary>
    internal int SelectedIndex => _selectedIndex;

    internal RectangleF PlayButtonBounds => _playButton.Bounds;

    internal RectangleF CreateButtonBounds => _createButton.Bounds;

    internal RectangleF EditButtonBounds => _editButton.Bounds;

    internal RectangleF DeleteButtonBounds => _deleteButton.Bounds;

    internal RectangleF RecreateButtonBounds => _recreateButton.Bounds;

    internal RectangleF ConfirmDeleteButtonBounds => _confirmDeleteButton.Bounds;

    internal RectangleF CreateAndPlayButtonBounds => _formConfirmButton.Bounds;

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
            _formConfirmButton,
            _formCancelButton);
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
            const float formW = 520f;
            float fx = MathF.Floor((width - formW) * 0.5f);
            float fy = bandTop + 46f;
            _nameField.Bounds = new RectangleF(fx, fy, formW, 40f);
            if (_mode == WorldScreenMode.Create)
            {
                _seedField.Bounds = new RectangleF(fx, fy + 86f, formW, 40f);
                _gameModePicker.Bounds = new RectangleF(fx, fy + 140f, formW, 38f);
                _allowCheatsCheckbox.Bounds = new RectangleF(fx, fy + 190f, formW, 46f);
            }
            else
            {
                _seedField.Bounds = default;
                _gameModePicker.Bounds = new RectangleF(fx, fy + 58f, formW, 38f);
                _allowCheatsCheckbox.Bounds = new RectangleF(fx, fy + 108f, formW, 46f);
            }

            float halfW = MathF.Floor((formW - 14f) * 0.5f);
            float btnY = bandBottom + 24f;
            _formConfirmButton.Bounds = new RectangleF(fx, btnY, halfW, 40f);
            _formCancelButton.Bounds = new RectangleF(fx + halfW + 14f, btnY, formW - halfW - 14f, 40f);
            return new RectangleF(fx, bandTop, formW, _formConfirmButton.Bounds.Bottom - bandTop);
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
                    _rowButtons[i].Style = MenuButtonStyle.NeutralSlate;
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
        _confirmDeleteButton.Bounds = _playButton.Bounds with { Y = row2Y, Height = 34f };
        _cancelDeleteButton.Bounds = _createButton.Bounds with { Y = row2Y, Height = 34f };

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
            this.UpdateFormMode(context, kb, mousePos, leftDown, leftPressed, dt, busy);
            return;
        }

        if (kb.IsKeyPressed(Key.Escape) && !busy)
        {
            if (_confirmingDelete)
            {
                _confirmingDelete = false;
                this.SetStatus(string.Empty, isError: false);
                return;
            }

            ChangeTo(context, () => new StartScene(this.Flow));
            return;
        }

        if (!busy && leftPressed)
        {
            _searchField.IsFocused = _searchField.Bounds.Contains(mousePos);
        }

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
                this.EnsureSelectedVisible();
            }
            else if (kb.IsKeyPressed(Key.Up))
            {
                _selectedIndex = (_selectedIndex - 1 + _filteredWorlds.Count) % _filteredWorlds.Count;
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
                bool isDoubleClick = _lastClickedIndex == worldIdx && (this.Elapsed - _lastClickTime) <= DoubleClickSeconds;
                _lastClickedIndex = worldIdx;
                _lastClickTime = this.Elapsed;
                _selectedIndex = worldIdx;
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
            if (_cancelDeleteButton.Update(mousePos, leftDown, leftPressed, dt))
            {
                _confirmingDelete = false;
                this.SetStatus(string.Empty, isError: false);
            }
            else if (_confirmDeleteButton.Update(mousePos, leftDown, leftPressed, dt) &&
                     _selectedIndex >= 0 && _selectedIndex < _filteredWorlds.Count)
            {
                _ = this.Flow.Worlds.Delete(_filteredWorlds[_selectedIndex].Id);
                _confirmingDelete = false;
                this.ReloadWorlds();
                this.SetStatus(GameText.Get("singleplayer.status.deleted"), isError: false);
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

        if (_backButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            ChangeTo(context, () => new StartScene(this.Flow));
            return;
        }

        if (_createButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            this.OpenCreateMode();
            return;
        }

        if (_editButton.Update(mousePos, leftDown, leftPressed, dt) && hasSelection)
        {
            this.OpenEditMode(_filteredWorlds[_selectedIndex]);
            return;
        }

        if (_recreateButton.Update(mousePos, leftDown, leftPressed, dt) && hasSelection)
        {
            this.OpenRecreateMode(_filteredWorlds[_selectedIndex]);
            return;
        }

        if (_deleteButton.Update(mousePos, leftDown, leftPressed, dt) && hasSelection)
        {
            _confirmingDelete = true;
            this.SetStatus(GameText.Format("singleplayer.status.confirm_delete", new TextArg("name", _filteredWorlds[_selectedIndex].Name)), isError: true);
            return;
        }

        bool playClicked = _playButton.Update(mousePos, leftDown, leftPressed, dt);
        bool enter = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        if (!busy && (playClicked || (enter && !_searchField.IsFocused)))
        {
            if (hasSelection)
            {
                this.BeginLaunch(context, _filteredWorlds[_selectedIndex]);
            }
            else if (_filteredWorlds.Count == 0 && enter)
            {
                this.OpenCreateMode();
            }
        }
    }

    /// <summary>Opens the Create New World view (tests &amp; UI).</summary>
    internal void OpenCreateMode()
    {
        _mode = WorldScreenMode.Create;
        _editingWorld = null;
        _confirmingDelete = false;
        _formFieldFocus = 0;
        _formConfirmButton.Text = GameText.Get("singleplayer.create_play");
        _nameField.Text = GameText.Get("singleplayer.default_name");
        _seedField.Text = string.Empty;
        _nameField.IsFocused = true;
        _seedField.IsFocused = false;
        _gameModePicker.IsEnabled = true;
        _gameModePicker.Index = 0;
        this.RefreshGameModePickerText();
        _allowCheatsCheckbox.IsChecked = false;
        _allowCheatsCheckbox.IsFocused = false;
        this.SetStatus(string.Empty, isError: false);
    }

    /// <summary>Opens Create New World pre-filled with the selected world's name copy and seed (tests &amp; UI).</summary>
    internal void OpenRecreateMode(LocalWorldEntry source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _mode = WorldScreenMode.Create;
        _editingWorld = null;
        _confirmingDelete = false;
        _formFieldFocus = 0;
        _formConfirmButton.Text = GameText.Get("singleplayer.create_play");
        _nameField.Text = GameText.Format("singleplayer.copy_name", new TextArg("name", source.Name));
        _seedField.Text = source.Seed.ToString(CultureInfo.InvariantCulture);
        _nameField.IsFocused = true;
        _seedField.IsFocused = false;
        _gameModePicker.IsEnabled = true;
        _gameModePicker.Index = source.DefaultGameMode == GameMode.Creative ? 1 : 0;
        this.RefreshGameModePickerText();
        _allowCheatsCheckbox.IsChecked = source.AllowCheats;
        _allowCheatsCheckbox.IsFocused = false;
        this.SetStatus(string.Empty, isError: false);
    }

    /// <summary>Gets or sets the active Allow Cheats toggle state (tests &amp; UI).</summary>
    internal bool AllowCheatsChecked
    {
        get => _allowCheatsCheckbox.IsChecked;
        set
        {
            _allowCheatsCheckbox.IsChecked = value;
            if (_mode == WorldScreenMode.Edit)
            {
                _gameModePicker.IsEnabled = value;
                if (!value && _editingWorld is { } target)
                {
                    _gameModePicker.Index = target.DefaultGameMode == GameMode.Creative ? 1 : 0;
                    this.RefreshGameModePickerText();
                }
            }
        }
    }

    /// <summary>Opens Rename World mode for <paramref name="world"/> (tests &amp; UI).</summary>
    internal void OpenEditMode(LocalWorldEntry world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _mode = WorldScreenMode.Edit;
        _editingWorld = world;
        _confirmingDelete = false;
        _formFieldFocus = 0;
        _formConfirmButton.Text = GameText.Get("multiplayer.save");
        _nameField.Text = world.Name;
        _seedField.Text = string.Empty;
        _nameField.IsFocused = true;
        _gameModePicker.Index = world.DefaultGameMode == GameMode.Creative ? 1 : 0;
        _gameModePicker.IsEnabled = world.AllowCheats;
        this.RefreshGameModePickerText();
        _allowCheatsCheckbox.IsChecked = world.AllowCheats;
        _allowCheatsCheckbox.IsFocused = false;
        this.SetStatus(string.Empty, isError: false);
    }

    /// <summary>Submits the active Create or Edit form (tests &amp; UI).</summary>
    internal void SubmitCreateWorld() => this.SubmitCreateWorld(context: null);

    private void SubmitCreateWorld(SceneContext? context)
    {
        string rawName = _nameField.Text.Trim();
        string worldName = rawName.Length > 0 ? rawName : GameText.Get("singleplayer.default_name");
        if (_mode == WorldScreenMode.Edit && _editingWorld is { } target)
        {
            GameMode nextMode = _allowCheatsCheckbox.IsChecked ? this.SelectedGameMode : target.DefaultGameMode;
            LocalWorldEntry updated = this.Flow.Worlds.Update(target.Id, worldName, _allowCheatsCheckbox.IsChecked, nextMode);
            _mode = WorldScreenMode.List;
            _editingWorld = null;
            this.ReloadWorlds(selectId: updated.Id);
            this.SetStatus(string.Empty, isError: false);
            return;
        }

        ulong seed = ResolveSeed(_seedField.Text);
        LocalWorldEntry created = this.Flow.Worlds.Create(worldName, seed, _allowCheatsCheckbox.IsChecked, this.SelectedGameMode);
        _mode = WorldScreenMode.List;
        _searchField.Text = string.Empty;
        _lastQuery = string.Empty;
        this.ReloadWorlds(selectId: created.Id);
        this.BeginLaunch(context, created);
    }

    private void UpdateFormMode(SceneContext context, KeyboardSnapshot kb, Vector2 mousePos, bool leftDown, bool leftPressed, float dt, bool busy)
    {
        if (kb.IsKeyPressed(Key.Escape) && !busy)
        {
            _mode = WorldScreenMode.List;
            _editingWorld = null;
            this.SetStatus(string.Empty, isError: false);
            return;
        }

        if (_mode == WorldScreenMode.Create && kb.IsKeyPressed(Key.Tab))
        {
            _formFieldFocus = (_formFieldFocus + 1) % 2;
        }

        if (!busy && leftPressed)
        {
            if (_nameField.Bounds.Contains(mousePos))
            {
                _formFieldFocus = 0;
            }
            else if (_mode == WorldScreenMode.Create && _seedField.Bounds.Contains(mousePos))
            {
                _formFieldFocus = 1;
            }
        }

        _nameField.IsFocused = !busy && _formFieldFocus == 0;
        _seedField.IsFocused = !busy && _mode == WorldScreenMode.Create && _formFieldFocus == 1;
        _nameField.Update(dt, mousePos, leftPressed: false);
        if (_mode == WorldScreenMode.Create)
        {
            _seedField.Update(dt, mousePos, leftPressed: false);
        }

        _ = _allowCheatsCheckbox.Update(mousePos, !busy && leftPressed, dt);
        if (_mode == WorldScreenMode.Edit)
        {
            _gameModePicker.IsEnabled = _allowCheatsCheckbox.IsChecked;
            if (!_allowCheatsCheckbox.IsChecked && _editingWorld is { } editing)
            {
                _gameModePicker.Index = editing.DefaultGameMode == GameMode.Creative ? 1 : 0;
            }
        }
        else
        {
            _gameModePicker.IsEnabled = true;
        }

        if (_gameModePicker.IsEnabled && _gameModePicker.Update(mousePos, leftDown, !busy && leftPressed, dt) != 0)
        {
            this.RefreshGameModePickerText();
        }
        else
        {
            this.RefreshGameModePickerText();
        }

        _formConfirmButton.IsEnabled = !busy;
        _formConfirmButton.IsBusy = busy;
        _formCancelButton.IsEnabled = !busy;

        if (_formCancelButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            _mode = WorldScreenMode.List;
            _editingWorld = null;
            this.SetStatus(string.Empty, isError: false);
            return;
        }

        bool enter = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        if (_formConfirmButton.Update(mousePos, leftDown, leftPressed, dt) || (!busy && enter))
        {
            this.SubmitCreateWorld(context);
        }
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (_mode != WorldScreenMode.List)
        {
            _nameField.DrawSkin(spriteBatch, skin);
            if (_mode == WorldScreenMode.Create)
            {
                _seedField.DrawSkin(spriteBatch, skin);
            }

            _gameModePicker.DrawSkin(spriteBatch, skin);
            _allowCheatsCheckbox.DrawSkin(spriteBatch, skin);
            _formConfirmButton.DrawSkin(spriteBatch, skin);
            _formCancelButton.DrawSkin(spriteBatch, skin);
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
            _nameField.DrawCursorGeometry(geometry, font);
            if (_mode == WorldScreenMode.Create)
            {
                _seedField.DrawCursorGeometry(geometry, font);
            }

            _allowCheatsCheckbox.DrawGeometry(geometry);
            _formConfirmButton.DrawOverlay(geometry);
            _formCancelButton.DrawOverlay(geometry);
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
            _nameField.DrawText(spriteBatch, font);
            if (_mode == WorldScreenMode.Create)
            {
                _seedField.DrawText(spriteBatch, font);
            }

            _gameModePicker.DrawText(spriteBatch, font);
            _allowCheatsCheckbox.DrawText(spriteBatch, font);
            _formConfirmButton.DrawText(spriteBatch, font);
            _formCancelButton.DrawText(spriteBatch, font);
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

        _ = _nameField.AppendChar(ch);
        if (_mode == WorldScreenMode.Create)
        {
            _ = _seedField.AppendChar(ch);
        }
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

        _nameField.Backspace();
        if (_mode == WorldScreenMode.Create)
        {
            _seedField.Backspace();
        }
    }

    private void ReloadWorlds(string? selectId = null)
    {
        _allWorlds = this.Flow.Worlds.List();
        this.ApplyFilter(selectId);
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

    private void RefreshGameModePickerText()
    {
        string modeLabel = GameText.Get(_gameModePicker.Index == 1 ? "gamemode.creative" : "gamemode.survival");
        _gameModePicker.Text = $"{GameText.Get("singleplayer.field.game_mode")}: {modeLabel}";
        _gameModePicker.IndexText = $"{_gameModePicker.Index + 1}/2";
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
