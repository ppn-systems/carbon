// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Menu.Server;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Abstractions.Configuration.Servers;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Full-width Minecraft-inspired Play Multiplayer Server Browser (ADR-037, ADR-064):
/// edge-to-edge middle list band of shipped + player-saved servers with connection signal bars, plus spacious
/// bottom rows for Join Server, Direct Connection, Add Server, Edit, Delete, Refresh, and Back.
/// </summary>
internal sealed class ServerSelectScene : MenuScene
{
    private const int VisibleRows = 5;
    private const float RowHeight = 60f;
    private const float RowPitch = 68f;
    private const float ListWidth = 680f;
    private const float FooterWidth = 660f;

    // Focus is a server index, or the server count for Back, or the server count plus one of these.
    private const int JoinSlot = 1;
    private const int DirectSlot = 2;
    private const int AddSlot = 3;
    private const int EditSlot = 4;
    private const int DeleteSlot = 5;
    private const int RefreshSlot = 6;

    internal enum BrowserMode
    {
        List,
        DirectConnect,
        AddServer,
        EditServer,
    }

    private readonly CachedText[] _statusLines = CachedText.CreateArray(VisibleRows);
    private readonly ScrollRange _rows = new();
    private readonly UiScrollBar _scrollBar = new();
    private readonly MenuRowPointer _rowPointer = new();
    private readonly ServerEntryForm _form = new();
    private readonly ServerChecks _checks;
    private readonly MenuDeleteQuestion _question = new();

    private readonly MenuButton _joinButton = new(GameText.Get("multiplayer.join"), MenuButtonStyle.Primary);
    private readonly MenuButton _directButton = new(GameText.Get("multiplayer.direct_connect"), MenuButtonStyle.Secondary);
    private readonly MenuButton _addButton = new(GameText.Get("multiplayer.add"), MenuButtonStyle.Secondary);
    private readonly MenuButton _editButton = new(GameText.Get("multiplayer.edit"), MenuButtonStyle.Secondary);
    private readonly MenuButton _deleteButton = new(GameText.Get("multiplayer.delete"), MenuButtonStyle.Danger);
    private readonly MenuButton _refreshButton = new(GameText.Get("multiplayer.refresh"), MenuButtonStyle.Secondary);
    private readonly MenuButton _backButton = new(GameText.Get("login.back"), MenuButtonStyle.Secondary);

    private GameServer? _deletingServer;
    private int _focus;
    private BrowserMode _mode = BrowserMode.List;
    private DoubleClickTracker _clicks;
    private UiRowList _list;
    private RectangleF _scrollTrack;
    private Vector2 _pointer;

    public ServerSelectScene(MenuFlow flow)
        : base(nameof(ServerSelectScene), flow, "server")
    {
        _checks = new ServerChecks(flow.Probe);
        this.ReloadServerList();
    }

    private IReadOnlyList<GameServer> Servers => this.Flow.Servers.Servers;

    /// <summary>Gets the focused row: a server index, or the server count for Back (tests).</summary>
    internal int FocusIndex => _focus;

    /// <summary>Gets the active browser mode (tests).</summary>
    internal BrowserMode Mode => _mode;

    /// <summary>Gets what the card of server <paramref name="index"/> shows (tests).</summary>
    internal ServerStatus StatusOf(int index) => _checks[index];

    /// <summary>Gets whether the scene is awaiting delete confirmation (tests).</summary>
    internal bool IsConfirmingDelete => _question.IsOpen;

    internal RectangleF DeleteButtonBounds => _deleteButton.Bounds;

    /// <inheritdoc/>
    protected override bool UseFullWidthBandLayout => true;

    /// <inheritdoc/>
    protected override float BandTop => 76f;

    /// <inheritdoc/>
    protected override float BandBottom(int canvasHeight) => canvasHeight - 124f;

    /// <inheritdoc/>
    protected override string? Header => GameText.Get(_mode switch
    {
        BrowserMode.DirectConnect => "multiplayer.direct_connect",
        BrowserMode.AddServer => "multiplayer.add",
        BrowserMode.EditServer => "multiplayer.edit",
        BrowserMode.List or _ => "login.header.server",
    });

    /// <inheritdoc/>
    protected override string? FooterHint => null;

    /// <summary>Returns the name the player sees for <paramref name="server"/>.</summary>
    public static string DisplayName(GameServer server)
    {
        ArgumentNullException.ThrowIfNull(server);
        return server.IsCustom ? GameText.Get("login.server.custom") : server.Name;
    }

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        base.Enter(context);
        this.AttachSounds(
            _joinButton,
            _directButton,
            _addButton,
            _editButton,
            _deleteButton,
            _refreshButton,
            _backButton,
            _form.ConfirmButton,
            _form.CancelButton);

        if (this.Flow.Servers.IsUserListUnreadable)
        {
            this.SetStatus(GameText.Get("multiplayer.status.read_failed"), isError: true);
        }

        _checks.Start(this.Servers);
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        _checks.Cancel();
        base.Leave(context);
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height)
    {
        float bandTop = this.BandTop;
        float bandBottom = this.BandBottom(height);
        if (_mode != BrowserMode.List)
        {
            _scrollTrack = default;
            return _form.Layout(width, bandTop, bandBottom);
        }

        float listX = MathF.Floor((width - ListWidth) * 0.5f);
        float startY = bandTop + 18f;
        float listHeight = (VisibleRows * RowPitch) - (RowPitch - RowHeight);
        _list = new UiRowList(new RectangleF(listX, startY, ListWidth, listHeight), RowHeight, RowPitch, _rows);
        _scrollTrack = new RectangleF(listX + ListWidth + 10f, startY, UiScrollBar.Width, listHeight);

        float footerX = MathF.Floor((width - FooterWidth) * 0.5f);
        float row1Y = bandBottom + 8f;
        float row2Y = bandBottom + 50f;
        float topColW = MathF.Floor((FooterWidth - 24f) / 3f);
        _joinButton.Bounds = new RectangleF(footerX, row1Y, topColW, 36f);
        _directButton.Bounds = new RectangleF(footerX + topColW + 12f, row1Y, topColW, 36f);
        _addButton.Bounds = new RectangleF(footerX + ((topColW + 12f) * 2f), row1Y, FooterWidth - ((topColW + 12f) * 2f), 36f);

        float botColW = MathF.Floor((FooterWidth - 36f) * 0.25f);
        _editButton.Bounds = new RectangleF(footerX, row2Y, botColW, 34f);
        _deleteButton.Bounds = new RectangleF(footerX + botColW + 12f, row2Y, botColW, 34f);
        _refreshButton.Bounds = new RectangleF(footerX + ((botColW + 12f) * 2f), row2Y, botColW, 34f);
        _backButton.Bounds = new RectangleF(footerX + ((botColW + 12f) * 3f), row2Y, FooterWidth - ((botColW + 12f) * 3f), 34f);

        return new RectangleF(listX, bandTop, ListWidth, _backButton.Bounds.Bottom - bandTop);
    }

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        _checks.Collect();
        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        bool leftDown = mouse.IsButtonDown(MouseButton.Left);
        bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);
        Vector2 mousePos = this.PointerPosition(in mouse);
        _pointer = mousePos;

        if (_mode != BrowserMode.List)
        {
            this.UpdateForm(context, kb, mousePos, leftDown, leftPressed, dt);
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

        if (kb.IsKeyPressed(Key.Escape) || _backButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            ChangeTo(context, () => new StartScene(this.Flow));
            return;
        }

        if (Math.Abs(mouse.ScrollDelta.Y) > 0.01f)
        {
            _ = _rows.Step(mouse.ScrollDelta.Y > 0f ? -1 : 1);
        }

        bool shift = kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight);
        if (kb.IsKeyPressed(Key.Tab))
        {
            this.TabFocus(shift ? -1 : 1);
        }
        else if (kb.IsKeyPressed(Key.Down))
        {
            this.MoveFocus(+1);
        }
        else if (kb.IsKeyPressed(Key.Up))
        {
            this.MoveFocus(-1);
        }

        bool barUsedPointer = _scrollBar.HandlePointer(in _scrollTrack, _rows, mousePos, leftPressed, leftDown);
        int clicked = _rowPointer.Update(_list, mousePos, leftPressed && !barUsedPointer, this.Flow.Audio);
        if (clicked >= 0)
        {
            bool isDoubleClick = _clicks.Click(clicked, this.Elapsed);
            _focus = clicked;
            this.Flow.Target.SelectedServer = this.Servers[clicked];
            if (isDoubleClick)
            {
                ChangeTo(context, () => new ServerJoinScene(this.Flow));
                return;
            }
        }

        int count = this.Servers.Count;
        GameServer? activeServer = _focus >= 0 && _focus < count ? this.Servers[_focus] : this.Flow.Target.SelectedServer;
        bool canEditOrDelete = activeServer is { IsUserAdded: true };
        _joinButton.IsEnabled = activeServer is not null;
        _editButton.IsEnabled = canEditOrDelete;
        _deleteButton.IsEnabled = canEditOrDelete;
        _joinButton.IsFocused = _focus == count + JoinSlot;
        _directButton.IsFocused = _focus == count + DirectSlot;
        _addButton.IsFocused = _focus == count + AddSlot;
        _editButton.IsFocused = _focus == count + EditSlot;
        _deleteButton.IsFocused = _focus == count + DeleteSlot;
        _refreshButton.IsFocused = _focus == count + RefreshSlot;
        _backButton.IsFocused = _focus == count;

        bool activate = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter) || kb.IsKeyPressed(Key.Space);
        if (this.Pressed(_joinButton, JoinSlot, activate, mousePos, leftDown, leftPressed, dt) && activeServer is not null)
        {
            this.Flow.Target.SelectedServer = activeServer;
            ChangeTo(context, () => new ServerJoinScene(this.Flow));
            return;
        }

        if (this.Pressed(_directButton, DirectSlot, activate, mousePos, leftDown, leftPressed, dt))
        {
            this.EnterDirectConnectMode();
            return;
        }

        if (this.Pressed(_addButton, AddSlot, activate, mousePos, leftDown, leftPressed, dt))
        {
            this.EnterAddMode();
            return;
        }

        if (this.Pressed(_editButton, EditSlot, activate, mousePos, leftDown, leftPressed, dt) && canEditOrDelete && activeServer is not null)
        {
            this.EnterEditMode(activeServer);
            return;
        }

        if (this.Pressed(_deleteButton, DeleteSlot, activate, mousePos, leftDown, leftPressed, dt) && canEditOrDelete && activeServer is not null)
        {
            _deletingServer = activeServer;
            this.SetStatus(string.Empty, isError: false);
            _question.Open(
                GameText.Get("multiplayer.delete"),
                GameText.Format("multiplayer.status.confirm_delete", new TextArg("name", DisplayName(activeServer))),
                GameText.Get("multiplayer.confirm_delete"),
                GameText.Get("singleplayer.cancel"));
            return;
        }

        if (this.Pressed(_refreshButton, RefreshSlot, activate, mousePos, leftDown, leftPressed, dt))
        {
            _checks.Start(this.Servers);
            return;
        }

        if (activate)
        {
            if (_focus >= 0 && _focus < count)
            {
                this.Flow.Target.SelectedServer = this.Servers[_focus];
                ChangeTo(context, () => new ServerJoinScene(this.Flow));
            }
            else if (_focus == count)
            {
                ChangeTo(context, () => new StartScene(this.Flow));
            }
        }
    }

    // A click or Enter/Space on the focused button; the button is updated either way, so its animation runs.
    private bool Pressed(MenuButton button, int slot, bool activate, Vector2 mousePos, bool leftDown, bool leftPressed, float dt)
    {
        bool clicked = button.Update(mousePos, leftDown, leftPressed, dt);
        return clicked || (activate && button.IsEnabled && _focus == this.Servers.Count + slot);
    }

    private void Answer(MenuFormAction answer)
    {
        if (answer == MenuFormAction.None || _deletingServer is not { } server)
        {
            return;
        }

        _deletingServer = null;
        if (answer == MenuFormAction.Submit)
        {
            this.RemoveServer(server);
            return;
        }

        _focus = Math.Max(0, this.IndexOf(server));
    }

    internal void EnterDirectConnectMode()
    {
        _form.OpenDirect(this.Flow.Target.SelectedServer);
        this.ShowForm(BrowserMode.DirectConnect);
    }

    internal void EnterAddMode()
    {
        _form.OpenAdd();
        this.ShowForm(BrowserMode.AddServer);
    }

    internal void EnterEditMode(GameServer server)
    {
        _form.OpenEdit(server);
        this.ShowForm(BrowserMode.EditServer);
    }

    private void ShowForm(BrowserMode mode)
    {
        _mode = mode;
        this.SetStatus(string.Empty, isError: false);
    }

    private void UpdateForm(SceneContext context, KeyboardSnapshot kb, Vector2 mousePos, bool leftDown, bool leftPressed, float dt)
    {
        switch (_form.Update(kb, mousePos, leftDown, leftPressed, dt))
        {
            case MenuFormAction.Cancel:
                _mode = BrowserMode.List;
                this.SetStatus(string.Empty, isError: false);
                break;
            case MenuFormAction.Submit:
                this.SubmitForm(context);
                break;
            case MenuFormAction.None:
            default:
                break;
        }
    }

    private void SubmitForm(SceneContext context)
    {
        GameServer? server;
        try
        {
            server = _form.Submit(this.Flow.Servers);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            this.ReportSaveFailure(ex);
            return;
        }

        if (server is null)
        {
            this.SetStatus(GameText.Get("login.error.invalid_gateway"), isError: true);
            return;
        }

        this.Flow.Target.SelectedServer = server;
        if (_form.IsDirect)
        {
            ChangeTo(context, () => new ServerJoinScene(this.Flow));
            return;
        }

        _mode = BrowserMode.List;
        this.ReloadServerList();
        _checks.Start(this.Servers);
        this.SetStatus(string.Empty, isError: false);
    }

    internal void RemoveServer(GameServer server)
    {
        try
        {
            if (!this.Flow.Servers.RemoveUserServer(server))
            {
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            this.ReportSaveFailure(ex);
            return;
        }

        this.SetStatus(string.Empty, isError: false);

        if (this.Flow.Target.SelectedServer == server && this.Flow.Servers.Servers.Count > 0)
        {
            this.Flow.Target.SelectedServer = this.Flow.Servers.Servers[0];
        }

        this.ReloadServerList();
        _checks.Start(this.Servers);
    }

    private void ReportSaveFailure(Exception ex)
    {
        Console.Error.WriteLine($"[Servers] Could not write the server list: {ex.Message}");
        this.SetStatus(GameText.Get("multiplayer.status.save_failed"), isError: true);
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (_mode != BrowserMode.List)
        {
            _form.DrawSkins(spriteBatch, skin);
            return;
        }

        for (int i = _rows.First; i < _rows.First + _list.Drawn; i++)
        {
            _ = _list.TryGetRect(i, out RectangleF row);
            UiRow.Draw(spriteBatch, skin, in row, hover: i == _rowPointer.Hovered, chosen: this.Servers[i] == this.Flow.Target.SelectedServer);
        }

        _scrollBar.Draw(spriteBatch, skin, in _scrollTrack, _rows, _pointer);
        _joinButton.DrawSkin(spriteBatch, skin);
        _directButton.DrawSkin(spriteBatch, skin);
        _addButton.DrawSkin(spriteBatch, skin);
        _editButton.DrawSkin(spriteBatch, skin);
        _deleteButton.DrawSkin(spriteBatch, skin);
        _refreshButton.DrawSkin(spriteBatch, skin);
        _backButton.DrawSkin(spriteBatch, skin);
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        if (_mode != BrowserMode.List)
        {
            _form.DrawGeometry(geometry, font);
            return;
        }

        for (int i = _rows.First; i < _rows.First + _list.Drawn; i++)
        {
            _ = _list.TryGetRect(i, out RectangleF b);
            bool selected = this.Servers[i] == this.Flow.Target.SelectedServer;
            RectangleF thumb = new(b.X + 8f, b.Y + 8f, 44f, 44f);
            geometry.FillRectangle(in thumb, UiPalette.SlotFill);
            geometry.DrawRectangle(in thumb, selected ? UiPalette.BorderActive : UiPalette.BorderOuter, 1.5f);
            Vector2 icon = new(thumb.X + (thumb.Width * 0.5f), thumb.Y + (thumb.Height * 0.5f));
            if (selected)
            {
                MenuIcons.DrawCheck(geometry, icon, UiPalette.BorderActive);
            }
            else
            {
                MenuIcons.DrawField(geometry, MenuFieldIcon.Globe, icon, MenuPalette.Icon);
            }

            MenuEmblems.DrawSignal(geometry, b, _checks[i]);
            if (i == _focus && !_question.IsOpen)
            {
                MenuButton.DrawFocusRing(geometry, in b, this.Elapsed);
            }
        }

        _joinButton.DrawOverlay(geometry);
        _directButton.DrawOverlay(geometry);
        _addButton.DrawOverlay(geometry);
        _editButton.DrawOverlay(geometry);
        _deleteButton.DrawOverlay(geometry);
        _refreshButton.DrawOverlay(geometry);
        _backButton.DrawOverlay(geometry);
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (_mode != BrowserMode.List)
        {
            _form.DrawTexts(spriteBatch, font);
            return;
        }

        ColorRgba black = UiPalette.TextOutline;
        for (int i = _rows.First; i < _rows.First + _list.Drawn; i++)
        {
            _ = _list.TryGetRect(i, out RectangleF b);
            bool selected = this.Servers[i] == this.Flow.Target.SelectedServer;
            float textW = b.Width - 68f - 64f;
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, DisplayName(this.Servers[i]), new Vector2(b.X + 64f, b.Y + 10f), textW, selected ? UiPalette.TextWarm : UiPalette.TextPrimary, black, 1f);

            ServerStatus status = _checks[i];
            string line = status.QualityKey is { } qualityKey
                ? _statusLines[i - _rows.First].Format("login.server_status.line", new TextArg("status", GameText.Get(status.StatusKey)), new TextArg("quality", GameText.Get(qualityKey)))
                : GameText.Get(status.StatusKey);
            ColorRgba color = status.Health switch
            {
                ServerHealth.Online => MenuPalette.SuccessText,
                ServerHealth.Unreachable => MenuPalette.ErrorText,
                ServerHealth.Checking => UiPalette.TextMuted,
                _ => UiPalette.TextMuted,
            };
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, line, new Vector2(b.X + 64f, b.Y + 32f), textW, color, black, 1f);
        }

        _joinButton.DrawText(spriteBatch, font);
        _directButton.DrawText(spriteBatch, font);
        _addButton.DrawText(spriteBatch, font);
        _editButton.DrawText(spriteBatch, font);
        _deleteButton.DrawText(spriteBatch, font);
        _refreshButton.DrawText(spriteBatch, font);
        _backButton.DrawText(spriteBatch, font);
        if (this.Skin is { } skin)
        {
            _question.Draw(spriteBatch, skin, font, this.CanvasWidth, this.CanvasHeight);
        }
    }

    /// <inheritdoc/>
    protected override void OnCharacter(char ch)
    {
        if (_mode != BrowserMode.List)
        {
            _form.AppendChar(ch);
        }
    }

    /// <inheritdoc/>
    protected override void OnBackspace()
    {
        if (_mode != BrowserMode.List)
        {
            _form.Backspace();
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _checks.Dispose();
        }

        base.Dispose(disposing);
    }

    private int IndexOf(GameServer server)
    {
        for (int i = 0; i < this.Servers.Count; i++)
        {
            if (this.Servers[i] == server)
            {
                return i;
            }
        }

        return -1;
    }

    private void ReloadServerList()
    {
        _rows.Resize(this.Servers.Count, VisibleRows);
        _focus = Math.Max(0, this.IndexOf(this.Flow.Target.SelectedServer));
        this.EnsureFocusedVisible();
    }

    // Up and Down stay on the list and Back; from a footer button they return to it.
    private void MoveFocus(int step)
    {
        int servers = this.Servers.Count;
        int count = servers + 1;
        _focus = _focus >= count
            ? step > 0 ? 0 : Math.Max(0, servers - 1)
            : (((_focus + step) % count) + count) % count;
        if (_focus >= 0 && _focus < servers)
        {
            this.Flow.Target.SelectedServer = this.Servers[_focus];
            this.EnsureFocusedVisible();
        }
    }

    // The list is one Tab stop (Up and Down move in it), so the buttons act on the chosen server. Then the footer as
    // it reads, skipping the disabled ones; Back comes last.
    private void TabFocus(int step)
    {
        int back = this.Servers.Count;
        const int count = RefreshSlot + 2;
        int position = _focus < back ? 0 : _focus == back ? count - 1 : _focus - back;
        bool editable = this.Flow.Target.SelectedServer.IsUserAdded;
        do
        {
            position = (position + step + count) % count;
        }
        while ((position == 0 && back == 0) || (!editable && position is EditSlot or DeleteSlot));

        _focus = position == 0 ? Math.Max(0, this.IndexOf(this.Flow.Target.SelectedServer)) : position == count - 1 ? back : back + position;
        this.EnsureFocusedVisible();
    }

    private void EnsureFocusedVisible()
    {
        if (_focus >= 0 && _focus < this.Servers.Count)
        {
            _ = _rows.Reveal(_focus);
        }
    }
}
