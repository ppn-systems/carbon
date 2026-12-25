// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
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
    }

    private static readonly ListFocus[] s_listRing =
    [
        ListFocus.Search, ListFocus.List, ListFocus.Play, ListFocus.Create,
        ListFocus.Edit, ListFocus.Delete, ListFocus.Recreate, ListFocus.Back,
    ];

    private readonly LocalWorldList _worlds;
    private readonly LocalWorldRowPainter _rowPainter = new(VisibleRows);
    private readonly MenuRowPointer _rowPointer = new();
    private readonly UiScrollBar _scrollBar = new();
    private readonly MenuDeleteQuestion _question = new();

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

    private readonly LocalWorldForm _form = new();
    private WorldScreenMode _mode = WorldScreenMode.List;
    private ListFocus _focus = ListFocus.List;
    private DoubleClickTracker _clicks;
    private RectangleF _emptyBox;
    private UiRowList _list;
    private RectangleF _scrollTrack;
    private Vector2 _pointer;

    public SingleplayerWorldScene(MenuFlow flow)
        : base(nameof(SingleplayerWorldScene), flow, "singleplayer")
    {
        _worlds = new LocalWorldList(flow.Worlds, VisibleRows);
        this.ReloadWorlds();
    }

    /// <summary>Gets whether the scene is currently showing the Create New World form (tests).</summary>
    internal bool IsCreateMode => _mode == WorldScreenMode.Create;

    /// <summary>Gets whether the scene is currently showing Edit/Rename mode (tests).</summary>
    internal bool IsEditMode => _mode == WorldScreenMode.Edit;

    /// <summary>Gets the game mode chosen in the world form (tests).</summary>
    internal GameMode SelectedGameMode => _form.SelectedGameMode;

    /// <summary>Gets whether the scene is awaiting delete confirmation (tests).</summary>
    internal bool IsConfirmingDelete => _question.IsOpen;

    /// <summary>Gets the filtered worlds currently listed (tests).</summary>
    internal IReadOnlyList<LocalWorldEntry> Worlds => _worlds.Items;

    /// <summary>Gets the search box widget (tests).</summary>
    internal MenuTextField SearchField => _searchField;

    /// <summary>Gets the world name field in Create/Edit mode (tests).</summary>
    internal MenuTextField NameField => _form.NameField;

    /// <summary>Gets the seed field in Create mode (tests).</summary>
    internal MenuTextField SeedField => _form.SeedField;

    internal RectangleF PlayButtonBounds => _playButton.Bounds;

    internal RectangleF DeleteButtonBounds => _deleteButton.Bounds;

    internal RectangleF ConfirmDeleteButtonBounds => _question.ConfirmBounds(this.CanvasWidth, this.CanvasHeight);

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
            _form.ConfirmButton,
            _form.CancelButton);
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
            return _form.Layout(width, bandTop, bandBottom);
        }

        float searchW = 480f;
        _searchField.Bounds = new RectangleF(MathF.Floor((width - searchW) * 0.5f), 54f, searchW, 38f);

        float listX = MathF.Floor((width - ListWidth) * 0.5f);
        float startY = bandTop + 14f;
        float listHeight = (VisibleRows * RowPitch) - (RowPitch - RowHeight);
        _list = new UiRowList(new RectangleF(listX, startY, ListWidth, listHeight), RowHeight, RowPitch, _worlds.Rows);
        _emptyBox = new RectangleF(listX, startY, ListWidth, RowHeight);
        _scrollTrack = new RectangleF(listX + ListWidth + 10f, startY, UiScrollBar.Width, listHeight);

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

        return new RectangleF(listX, bandTop, ListWidth, _backButton.Bounds.Bottom - bandTop);
    }

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        bool leftDown = mouse.IsButtonDown(MouseButton.Left);
        bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);
        Vector2 mousePos = this.PointerPosition(in mouse);
        _pointer = mousePos;

        if (_mode != WorldScreenMode.List)
        {
            switch (_form.Update(kb, mousePos, leftDown, leftPressed, dt))
            {
                case MenuFormAction.Cancel:
                    this.CloseForm();
                    break;
                case MenuFormAction.Submit:
                    this.SubmitForm(context);
                    break;
                case MenuFormAction.None:
                default:
                    break;
            }

            return;
        }

        bool asking = _question.IsOpen;
        MenuFormAction answer = _question.Update(
            kb, mousePos, leftDown, leftPressed, this.CanvasWidth, this.CanvasHeight, this.Elapsed, this.ReducedMotion, this.Flow.Audio);
        if (asking)
        {
            _rowPointer.Clear();
            this.Answer(answer);
            return;
        }

        if (kb.IsKeyPressed(Key.Escape))
        {
            ChangeTo(context, () => new StartScene(this.Flow));
            return;
        }

        if (leftPressed)
        {
            _searchField.IsFocused = _searchField.Bounds.Contains(mousePos);
        }

        bool tab = kb.IsKeyPressed(Key.Tab);
        this.SyncSearchFocus();
        if (tab)
        {
            this.MoveFocus(reverse: kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight));
        }

        bool enter = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        bool activate = !tab && (enter || kb.IsKeyPressed(Key.Space));
        _searchField.Update(dt, mousePos, leftPressed: false);
        _worlds.Filter(_searchField.Text);

        if (Math.Abs(mouse.ScrollDelta.Y) > 0.01f)
        {
            _ = _worlds.Rows.Step(mouse.ScrollDelta.Y > 0f ? -1 : 1);
        }

        if (_worlds.Items.Count > 0 && !_searchField.IsFocused)
        {
            int step = kb.IsKeyPressed(Key.Down) ? 1 : kb.IsKeyPressed(Key.Up) ? -1 : 0;
            if (step != 0)
            {
                _worlds.MoveSelection(step);
                _focus = ListFocus.List;
            }
        }

        bool barUsedPointer = _scrollBar.HandlePointer(in _scrollTrack, _worlds.Rows, mousePos, leftPressed, leftDown);
        int clicked = _rowPointer.Update(_list, mousePos, leftPressed && !barUsedPointer, this.Flow.Audio);
        if (clicked >= 0)
        {
            _ = _list.TryGetRect(clicked, out RectangleF row);
            bool clickedPlay = _worlds.SelectedIndex == clicked && mousePos.X >= row.Right - 48f;
            bool isDoubleClick = _clicks.Click(clicked, this.Elapsed);
            _worlds.Select(clicked);
            _focus = ListFocus.List;
            if (isDoubleClick || clickedPlay)
            {
                this.Launch(context, _worlds.Items[clicked]);
                return;
            }
        }

        LocalWorldEntry? selected = _worlds.Selected;
        bool hasSelection = selected is not null;
        _playButton.IsEnabled = hasSelection;
        _editButton.IsEnabled = hasSelection;
        _deleteButton.IsEnabled = hasSelection;
        _recreateButton.IsEnabled = hasSelection;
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

        if (this.Pressed(_editButton, ListFocus.Edit, activate, mousePos, leftDown, leftPressed, dt) && selected is not null)
        {
            this.OpenEditMode(selected);
            return;
        }

        if (this.Pressed(_recreateButton, ListFocus.Recreate, activate, mousePos, leftDown, leftPressed, dt) && selected is not null)
        {
            this.OpenRecreateMode(selected);
            return;
        }

        if (this.Pressed(_deleteButton, ListFocus.Delete, activate, mousePos, leftDown, leftPressed, dt) && selected is not null)
        {
            _searchField.IsFocused = false;
            this.SetStatus(string.Empty, isError: false);
            _question.Open(
                GameText.Get("singleplayer.delete"),
                GameText.Format("singleplayer.status.confirm_delete", new TextArg("name", selected.Name)),
                GameText.Get("singleplayer.confirm_delete"),
                GameText.Get("singleplayer.cancel"));
            return;
        }

        bool playPressed = this.Pressed(_playButton, ListFocus.Play, activate, mousePos, leftDown, leftPressed, dt);
        bool enterOnList = enter && !tab && _focus == ListFocus.List;
        if (playPressed || enterOnList)
        {
            if (selected is not null)
            {
                this.Launch(context, selected);
            }
            else if (enterOnList)
            {
                this.OpenCreateMode();
            }
        }
    }

    private void Answer(MenuFormAction answer)
    {
        if (answer == MenuFormAction.None)
        {
            return;
        }

        _focus = ListFocus.List;
        if (answer == MenuFormAction.Submit && _worlds.Selected is { } world)
        {
            this.DeleteWorld(world.Id);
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
        if (_searchField.IsFocused)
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
        do
        {
            _focus = FocusRing.Next(s_listRing, _focus, reverse);
        }
        while (_worlds.Selected is null && _focus is ListFocus.Play or ListFocus.Edit or ListFocus.Delete or ListFocus.Recreate);

        _searchField.IsFocused = _focus == ListFocus.Search;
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
        this.SetStatus(string.Empty, isError: false);
    }

    private void CloseForm()
    {
        _form.Close();
        _mode = WorldScreenMode.List;
        _focus = ListFocus.List;
        this.SetStatus(string.Empty, isError: false);
    }

    private void SubmitForm(SceneContext context)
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
            _worlds.Filter(string.Empty);
        }

        // Cleared before the list is read, so a folder that cannot be read stays reported.
        this.SetStatus(string.Empty, isError: false);
        this.ReloadWorlds(selectId: world.Id);
        if (!created)
        {
            return;
        }

        this.Launch(context, world);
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
        if (_worlds.Items.Count == 0)
        {
            skin.DrawInset(spriteBatch, in _emptyBox, UiPalette.SlotFill, UiPalette.BorderSubtle);
        }

        for (int i = _worlds.Rows.First; i < _worlds.Rows.First + _list.Drawn; i++)
        {
            _ = _list.TryGetRect(i, out RectangleF row);
            UiRow.Draw(spriteBatch, skin, in row, hover: i == _rowPointer.Hovered, chosen: i == _worlds.SelectedIndex);
        }

        _scrollBar.Draw(spriteBatch, skin, in _scrollTrack, _worlds.Rows, _pointer);
        _playButton.DrawSkin(spriteBatch, skin);
        _createButton.DrawSkin(spriteBatch, skin);
        _editButton.DrawSkin(spriteBatch, skin);
        _deleteButton.DrawSkin(spriteBatch, skin);
        _recreateButton.DrawSkin(spriteBatch, skin);
        _backButton.DrawSkin(spriteBatch, skin);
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
        for (int i = _worlds.Rows.First; i < _worlds.Rows.First + _list.Drawn; i++)
        {
            _ = _list.TryGetRect(i, out RectangleF row);
            bool selected = i == _worlds.SelectedIndex;
            _rowPainter.DrawGeometry(geometry, captionFont, i - _worlds.Rows.First, _worlds.Items[i], in row, selected, i == _rowPointer.Hovered);
            if (selected && _focus == ListFocus.List && !_question.IsOpen)
            {
                MenuButton.DrawFocusRing(geometry, in row, this.Elapsed);
            }
        }

        _playButton.DrawOverlay(geometry);
        _createButton.DrawOverlay(geometry);
        _editButton.DrawOverlay(geometry);
        _deleteButton.DrawOverlay(geometry);
        _recreateButton.DrawOverlay(geometry);
        _backButton.DrawOverlay(geometry);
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
        if (_worlds.Items.Count == 0)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("singleplayer.empty"), in _emptyBox, UiPalette.TextMuted, black, 1f);
        }

        BitmapFont titleFont = this.Flow.Ui.FontSet?.Ui ?? font;
        BitmapFont captionFont = this.Flow.Ui.FontSet?.Caption ?? font;
        for (int i = _worlds.Rows.First; i < _worlds.Rows.First + _list.Drawn; i++)
        {
            _ = _list.TryGetRect(i, out RectangleF row);
            _rowPainter.DrawTexts(spriteBatch, titleFont, captionFont, i - _worlds.Rows.First, _worlds.Items[i], in row, i == _worlds.SelectedIndex);
        }

        _playButton.DrawText(spriteBatch, font);
        _createButton.DrawText(spriteBatch, font);
        _editButton.DrawText(spriteBatch, font);
        _deleteButton.DrawText(spriteBatch, font);
        _recreateButton.DrawText(spriteBatch, font);
        _backButton.DrawText(spriteBatch, font);
        if (this.Skin is { } skin)
        {
            _question.Draw(spriteBatch, skin, font, this.CanvasWidth, this.CanvasHeight);
        }
    }

    /// <inheritdoc/>
    protected override void OnCharacter(char ch)
    {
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
        if (_mode == WorldScreenMode.List)
        {
            _searchField.Backspace();
            return;
        }

        _form.Backspace();
    }

    private void ReloadWorlds(string? selectId = null)
    {
        if (!_worlds.Reload(selectId))
        {
            this.SetStatus(GameText.Get("singleplayer.status.read_failed"), isError: true);
        }
    }

    private void DeleteWorld(string id)
    {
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

    private void Launch(SceneContext context, LocalWorldEntry world) => ChangeTo(context, () => new WorldLoadingScene(this.Flow, world));
}
