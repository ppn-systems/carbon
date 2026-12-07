// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Widgets;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Management;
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
    private const float RowPitch = 72f;
    private const float ListWidth = 680f;
    private const float FooterWidth = 660f;
    private const float DoubleClickSeconds = 0.40f;

    internal enum WorldScreenMode
    {
        List,
        Create,
        Edit,
    }

    private readonly List<LocalWorldEntry> _filteredWorlds = [];
    private readonly List<MenuButton> _rowButtons = [];
    private readonly CachedText[] _idLines = [new(), new(), new(), new(), new()];
    private readonly CachedText[] _metaLines = [new(), new(), new(), new(), new()];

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
        maxLength: 36);
    private readonly MenuTextField _seedField = new(
        GameText.Get("singleplayer.field.seed"),
        GameText.Get("singleplayer.hint.seed"),
        string.Empty,
        isPassword: false,
        maxLength: 32);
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
    private Task<bool>? _pendingLaunch;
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
    protected override float BandTop => _mode == WorldScreenMode.List ? 108f : 76f;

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

    private bool Busy => _pendingLaunch is not null;

    /// <summary>
    /// Converts user-supplied seed text into a deterministic <see cref="ulong"/> seed, or generates a random seed
    /// when left blank (ADR-064).
    /// </summary>
    internal static ulong ResolveSeed(string? rawSeed)
    {
        if (string.IsNullOrWhiteSpace(rawSeed))
        {
            return unchecked((ulong)Random.Shared.NextInt64(1, long.MaxValue));
        }

        string trimmed = rawSeed.Trim();
        if (ulong.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong numericSeed))
        {
            return numericSeed;
        }

        ulong hash = 14695981039346656037UL;
        byte[] bytes = Encoding.UTF8.GetBytes(trimmed);
        for (int i = 0; i < bytes.Length; i++)
        {
            hash ^= bytes[i];
            hash *= 1099511628211UL;
        }

        return hash == 0UL ? 1UL : hash;
    }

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
            float fy = bandTop + 56f;
            _nameField.Bounds = new RectangleF(fx, fy, formW, 40f);
            if (_mode == WorldScreenMode.Create)
            {
                _seedField.Bounds = new RectangleF(fx, fy + 94f, formW, 40f);
                _formConfirmButton.Text = GameText.Get("singleplayer.create_play");
            }
            else
            {
                _seedField.Bounds = default;
                _formConfirmButton.Text = GameText.Get("multiplayer.save");
            }

            float halfW = MathF.Floor((formW - 14f) * 0.5f);
            float btnY = bandBottom + 24f;
            _formConfirmButton.Bounds = new RectangleF(fx, btnY, halfW, 40f);
            _formCancelButton.Bounds = new RectangleF(fx + halfW + 14f, btnY, formW - halfW - 14f, 40f);
            return new RectangleF(fx, bandTop, formW, _formConfirmButton.Bounds.Bottom - bandTop);
        }

        float searchW = 460f;
        _searchField.Bounds = new RectangleF(MathF.Floor((width - searchW) * 0.5f), 54f, searchW, 38f);

        float listX = MathF.Floor((width - ListWidth) * 0.5f);
        float startY = bandTop + 16f;
        if (_filteredWorlds.Count == 0)
        {
            _emptyBox = new RectangleF(listX, startY, ListWidth, RowPitch - 8f);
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
                    int worldIdx = _scrollOffset + i;
                    _rowButtons[i].Bounds = new RectangleF(listX, startY + (i * RowPitch), ListWidth, RowPitch - 8f);
                    _rowButtons[i].Style = worldIdx == _selectedIndex ? MenuButtonStyle.PrimaryGold : MenuButtonStyle.NeutralSlate;
                }
                else
                {
                    _rowButtons[i].Bounds = default;
                }
            }

            if (_filteredWorlds.Count > VisibleRows)
            {
                float trackH = (VisibleRows * RowPitch) - 8f;
                _scrollTrack = new RectangleF(listX + ListWidth + 10f, startY, 6f, trackH);
                float thumbH = MathF.Max(28f, trackH * VisibleRows / _filteredWorlds.Count);
                float ratio = _scrollOffset / (float)Math.Max(1, _filteredWorlds.Count - VisibleRows);
                _scrollThumb = new RectangleF(_scrollTrack.X, startY + ((trackH - thumbH) * ratio), 6f, thumbH);
            }
            else
            {
                _scrollTrack = default;
                _scrollThumb = default;
            }
        }

        float footerX = MathF.Floor((width - FooterWidth) * 0.5f);
        float row1Y = bandBottom + 8f;
        float row2Y = bandBottom + 50f;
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
        if (this.CompletePendingLaunch(context))
        {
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
            this.UpdateFormMode(kb, mousePos, leftDown, leftPressed, dt, busy);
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
            int delta = mouse.ScrollDelta.Y > 0 ? -1 : 1;
            _scrollOffset = Math.Clamp(_scrollOffset + delta, 0, Math.Max(0, _filteredWorlds.Count - VisibleRows));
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
            _rowButtons[i].IsFocused = !busy && !_confirmingDelete && worldIdx == _selectedIndex;
            if (_rowButtons[i].Update(mousePos, leftDown, leftPressed, dt))
            {
                bool isDoubleClick = _lastClickedIndex == worldIdx && (this.Elapsed - _lastClickTime) <= DoubleClickSeconds;
                _lastClickedIndex = worldIdx;
                _lastClickTime = this.Elapsed;
                _selectedIndex = worldIdx;
                if (isDoubleClick)
                {
                    this.BeginLaunch(_filteredWorlds[worldIdx]);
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
                this.BeginLaunch(_filteredWorlds[_selectedIndex]);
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
        _nameField.Text = GameText.Get("singleplayer.default_name");
        _seedField.Text = string.Empty;
        _nameField.IsFocused = true;
        _seedField.IsFocused = false;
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
        _nameField.Text = GameText.Format("singleplayer.copy_name", new TextArg("name", source.Name));
        _seedField.Text = source.Seed.ToString(CultureInfo.InvariantCulture);
        _nameField.IsFocused = true;
        _seedField.IsFocused = false;
        this.SetStatus(string.Empty, isError: false);
    }

    /// <summary>Opens Rename World mode for <paramref name="world"/> (tests &amp; UI).</summary>
    internal void OpenEditMode(LocalWorldEntry world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _mode = WorldScreenMode.Edit;
        _editingWorld = world;
        _confirmingDelete = false;
        _formFieldFocus = 0;
        _nameField.Text = world.Name;
        _seedField.Text = string.Empty;
        _nameField.IsFocused = true;
        this.SetStatus(string.Empty, isError: false);
    }

    /// <summary>Submits the active Create or Edit form (tests &amp; UI).</summary>
    internal void SubmitCreateWorld()
    {
        string rawName = _nameField.Text.Trim();
        string worldName = rawName.Length > 0 ? rawName : GameText.Get("singleplayer.default_name");
        if (_mode == WorldScreenMode.Edit && _editingWorld is { } target)
        {
            LocalWorldEntry renamed = this.Flow.Worlds.Rename(target.Id, worldName);
            _mode = WorldScreenMode.List;
            _editingWorld = null;
            this.ReloadWorlds(selectId: renamed.Id);
            this.SetStatus(string.Empty, isError: false);
            return;
        }

        ulong seed = ResolveSeed(_seedField.Text);
        LocalWorldEntry created = this.Flow.Worlds.Create(worldName, seed);
        _mode = WorldScreenMode.List;
        _searchField.Text = string.Empty;
        _lastQuery = string.Empty;
        this.ReloadWorlds(selectId: created.Id);
        this.BeginLaunch(created);
    }

    private void UpdateFormMode(KeyboardSnapshot kb, Vector2 mousePos, bool leftDown, bool leftPressed, float dt, bool busy)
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
            this.SubmitCreateWorld();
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
                _rowButtons[i].DrawSkin(spriteBatch, skin);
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

            _formConfirmButton.DrawOverlay(geometry);
            _formCancelButton.DrawOverlay(geometry);
            return;
        }

        _searchField.DrawCursorGeometry(geometry, font);
        int visibleCount = Math.Min(VisibleRows, _filteredWorlds.Count - _scrollOffset);
        for (int i = 0; i < visibleCount; i++)
        {
            MenuButton row = _rowButtons[i];
            row.DrawOverlay(geometry);
            RectangleF thumb = new(row.Bounds.X + 8f, row.Bounds.Y + 6f, 52f, 52f);
            DrawWorldEmblem(geometry, in thumb, _filteredWorlds[_scrollOffset + i].Seed);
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
            int visibleCount = Math.Min(VisibleRows, _filteredWorlds.Count - _scrollOffset);
            for (int i = 0; i < visibleCount; i++)
            {
                int worldIdx = _scrollOffset + i;
                LocalWorldEntry world = _filteredWorlds[worldIdx];
                RectangleF b = _rowButtons[i].Bounds;
                float textX = b.X + 70f;
                float textW = b.Width - 84f;
                bool selected = worldIdx == _selectedIndex;

                string title = NineSliceUiSkin.TruncateToWidth(font, world.Name, textW, 1f);
                spriteBatch.DrawOutlinedString(font, title, new Vector2(textX, b.Y + 6f), selected ? UiPalette.TextWarm : UiPalette.TextPrimary, black, 1, 1f);

                string played = world.LastPlayedUtc.ToLocalTime().ToString(GameText.Get("singleplayer.date_format"), CultureInfo.InvariantCulture);
                string subLine = _idLines[i].Format(
                    "singleplayer.world_id_line",
                    new TextArg("id", world.Id),
                    new TextArg("played", played));
                spriteBatch.DrawOutlinedString(font, NineSliceUiSkin.TruncateToWidth(font, subLine, textW, 1f), new Vector2(textX, b.Y + 26f), UiPalette.TextMuted, black, 1, 1f);

                string meta = _metaLines[i].Format(
                    "singleplayer.world_meta",
                    new TextArg("seed", world.Seed.ToString(CultureInfo.InvariantCulture)),
                    new TextArg("mode", GameText.Get("singleplayer.mode_survival")));
                spriteBatch.DrawOutlinedString(font, NineSliceUiSkin.TruncateToWidth(font, meta, textW, 1f), new Vector2(textX, b.Y + 44f), UiPalette.TextMuted, black, 1, 1f);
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

    private static void DrawWorldEmblem(GeometryBatch geometry, in RectangleF rect, ulong seed)
    {
        byte r = (byte)(64 + ((seed >> 4) % 90));
        byte g = (byte)(96 + ((seed >> 12) % 96));
        byte b = (byte)(140 + ((seed >> 20) % 90));
        ColorRgba sky = new(r, g, b, 240);
        ColorRgba land = new((byte)(42 + (seed % 48)), (byte)(108 + ((seed >> 8) % 64)), (byte)(52 + ((seed >> 16) % 36)), 255);

        geometry.FillRectangle(in rect, sky);
        geometry.FillRectangle(new RectangleF(rect.X, rect.Y + (rect.Height * 0.56f), rect.Width, rect.Height * 0.44f), land);
        geometry.FillCircle(new Vector2(rect.X + (rect.Width * 0.72f), rect.Y + (rect.Height * 0.28f)), 6f, UiPalette.TextWarm);
        geometry.DrawRectangle(in rect, UiPalette.BorderOuter, 1.5f);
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

    private void EnsureSelectedVisible()
    {
        if (_selectedIndex < 0)
        {
            _scrollOffset = 0;
            return;
        }

        if (_selectedIndex < _scrollOffset)
        {
            _scrollOffset = _selectedIndex;
        }
        else if (_selectedIndex >= _scrollOffset + VisibleRows)
        {
            _scrollOffset = _selectedIndex - VisibleRows + 1;
        }

        _scrollOffset = Math.Clamp(_scrollOffset, 0, Math.Max(0, _filteredWorlds.Count - VisibleRows));
    }

    private void BeginLaunch(LocalWorldEntry world)
    {
        this.SetStatus(GameText.Get("singleplayer.status.starting"), isError: false);
        _pendingLaunch = this.LaunchWorldAsync(world);
    }

    private async Task<bool> LaunchWorldAsync(LocalWorldEntry world)
    {
        try
        {
            LocalWorldEndpoint endpoint = await this.Flow.LocalHost.StartAsync(world).ConfigureAwait(false);
            LocalWorldEntry updated = this.Flow.Worlds.TouchLastPlayed(world.Id);
            this.Flow.IsSingleplayer = true;
            this.Flow.ActiveLocalWorld = updated;
            this.Flow.SelectedServer = new GameServer(world.Id, updated.Name, endpoint.Host, endpoint.TcpPort);

            AuthOutcome auth = await this.Flow.Session.LoginAsync(endpoint.Host, endpoint.TcpPort, endpoint.Username, endpoint.Secret).ConfigureAwait(false);
            if (!auth.Succeeded)
            {
                await this.Flow.LocalHost.StopAsync().ConfigureAwait(false);
                this.Flow.IsSingleplayer = false;
                this.Flow.ActiveLocalWorld = null;
                this.SetStatus(auth.Message, isError: true);
                return false;
            }

            return true;
        }
        catch (FileNotFoundException)
        {
            await this.Flow.LocalHost.StopAsync().ConfigureAwait(false);
            this.Flow.IsSingleplayer = false;
            this.Flow.ActiveLocalWorld = null;
            this.SetStatus(GameText.Get("singleplayer.error.host_missing"), isError: true);
            return false;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            await Console.Error.WriteLineAsync($"[Singleplayer] Failed to launch local world: {ex.Message}").ConfigureAwait(false);
            await this.Flow.LocalHost.StopAsync().ConfigureAwait(false);
            this.Flow.IsSingleplayer = false;
            this.Flow.ActiveLocalWorld = null;
            this.SetStatus(GameText.Get("singleplayer.error.start_failed"), isError: true);
            return false;
        }
    }

    private bool CompletePendingLaunch(SceneContext context)
    {
        if (_pendingLaunch is not { IsCompleted: true } task)
        {
            return false;
        }

        _pendingLaunch = null;
        if (task.IsCompletedSuccessfully && task.Result)
        {
            ChangeTo(context, () => new CharacterSelectScene(this.Flow));
            return true;
        }

        return false;
    }
}
