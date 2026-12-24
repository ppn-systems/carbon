// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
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
    private const float RowPitch = 68f;
    private const float ListWidth = 680f;
    private const float FooterWidth = 660f;

    // Focus is a card index, or the server count for Back, or the server count plus one of these.
    private const int JoinSlot = 1;
    private const int DirectSlot = 2;
    private const int AddSlot = 3;
    private const int EditSlot = 4;
    private const int DeleteSlot = 5;
    private const int RefreshSlot = 6;
    private const int ConfirmDeleteSlot = 7;
    private const int CancelDeleteSlot = 8;

    private const int NameFocus = 0;
    private const int AddressFocus = 1;
    private const int SaveFocus = 2;
    private const int CancelFocus = 3;
    private const int FormFocusCount = 4;

    internal enum BrowserMode
    {
        List,
        DirectConnect,
        AddServer,
        EditServer,
    }

    private readonly List<GameServer> _servers = [];
    private readonly List<MenuButton> _cards = [];
    private readonly List<ServerStatus> _status = [];
    private readonly List<Task<TimeSpan?>?> _probes = [];
    private readonly CachedText[] _statusLines = [new(), new(), new(), new(), new()];

    private readonly MenuButton _joinButton = new(GameText.Get("multiplayer.join"), MenuButtonStyle.SecondaryEmerald);
    private readonly MenuButton _directButton = new(GameText.Get("multiplayer.direct_connect"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _addButton = new(GameText.Get("multiplayer.add"), MenuButtonStyle.PrimaryGold);
    private readonly MenuButton _editButton = new(GameText.Get("multiplayer.edit"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _deleteButton = new(GameText.Get("multiplayer.delete"), MenuButtonStyle.DangerRed);
    private readonly MenuButton _refreshButton = new(GameText.Get("multiplayer.refresh"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _backButton = new(GameText.Get("login.back"), MenuButtonStyle.NeutralSlate);

    private readonly MenuTextField _nameField = new(
        GameText.Get("multiplayer.field.name"),
        GameText.Get("multiplayer.hint.name"),
        string.Empty,
        isPassword: false,
        maxLength: 48);
    private readonly MenuTextField _addressField = new(
        GameText.Get("multiplayer.field.address"),
        GameText.Get("login.hint.server"),
        string.Empty,
        isPassword: false,
        maxLength: 96)
    {
        Icon = MenuFieldIcon.Globe,
    };
    private readonly MenuButton _confirmFormButton = new(GameText.Get("multiplayer.save"), MenuButtonStyle.SecondaryEmerald);
    private readonly MenuButton _cancelFormButton = new(GameText.Get("singleplayer.cancel"), MenuButtonStyle.NeutralSlate);

    private readonly MenuButton _confirmDeleteButton = new(GameText.Get("multiplayer.confirm_delete"), MenuButtonStyle.DangerRed);
    private readonly MenuButton _cancelDeleteButton = new(GameText.Get("singleplayer.cancel"), MenuButtonStyle.NeutralSlate);

    private CancellationTokenSource? _probing;
    private GameServer? _deletingServer;
    private int _focus;
    private int _scrollOffset;
    private BrowserMode _mode = BrowserMode.List;
    private GameServer? _editingServer;
    private int _formFieldFocus;
    private DoubleClickTracker _clicks;
    private RectangleF _scrollTrack;
    private RectangleF _scrollThumb;

    public ServerSelectScene(MenuFlow flow)
        : base(nameof(ServerSelectScene), flow, "server") =>
        this.ReloadServerList();

    /// <summary>Gets the focused row: a server index, or the server count for Back (tests).</summary>
    internal int FocusIndex => _focus;

    /// <summary>Gets the active browser mode (tests).</summary>
    internal BrowserMode Mode => _mode;

    /// <summary>Gets what the card of server <paramref name="index"/> shows (tests).</summary>
    internal ServerStatus StatusOf(int index) => _status[index];

    /// <summary>Gets whether the scene is awaiting delete confirmation (tests).</summary>
    internal bool IsConfirmingDelete => _deletingServer is not null;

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
            _confirmFormButton,
            _cancelFormButton,
            _confirmDeleteButton,
            _cancelDeleteButton);
        foreach (MenuButton card in _cards)
        {
            this.AttachSounds(card);
        }

        if (this.Flow.Servers.IsUserListUnreadable)
        {
            this.SetStatus(GameText.Get("multiplayer.status.read_failed"), isError: true);
        }

        this.StartProbes();
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        this.StopProbes();
        base.Leave(context);
    }

    /// <summary>Parses <c>host</c> or <c>host:port</c> (default port 57207).</summary>
    internal static bool TryParseAddress(string raw, out string host, out ushort port)
    {
        if (ServerAddress.TryParse(raw, out ServerAddress parsed))
        {
            host = parsed.Host;
            port = parsed.Port;
            return true;
        }

        host = string.Empty;
        port = ServerAddress.DefaultPort;
        return false;
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height)
    {
        float bandTop = this.BandTop;
        float bandBottom = this.BandBottom(height);
        if (_mode != BrowserMode.List)
        {
            _scrollTrack = default;
            _scrollThumb = default;
            const float formW = 520f;
            float fx = MathF.Floor((width - formW) * 0.5f);
            float fieldY = bandTop + 56f;
            bool showName = _mode is BrowserMode.AddServer or BrowserMode.EditServer;
            if (showName)
            {
                _nameField.Bounds = new RectangleF(fx, fieldY, formW, 40f);
                fieldY += 94f;
            }
            else
            {
                _nameField.Bounds = default;
            }

            _addressField.Bounds = new RectangleF(fx, fieldY, formW, 40f);
            float halfW = MathF.Floor((formW - 14f) * 0.5f);
            float btnY = bandBottom + 24f;
            _confirmFormButton.Bounds = new RectangleF(fx, btnY, halfW, 40f);
            _cancelFormButton.Bounds = new RectangleF(fx + halfW + 14f, btnY, formW - halfW - 14f, 40f);
            return new RectangleF(fx, bandTop, formW, _confirmFormButton.Bounds.Bottom - bandTop);
        }

        float listX = MathF.Floor((width - ListWidth) * 0.5f);
        float startY = bandTop + 18f;
        int visibleCount = Math.Min(VisibleRows, Math.Max(0, _servers.Count - _scrollOffset));
        for (int i = 0; i < _cards.Count; i++)
        {
            if (i >= _scrollOffset && i < _scrollOffset + visibleCount)
            {
                int rel = i - _scrollOffset;
                _cards[i].Bounds = new RectangleF(listX, startY + (rel * RowPitch), ListWidth, RowPitch - 8f);
                _cards[i].Style = _servers[i] == this.Flow.SelectedServer ? MenuButtonStyle.PrimaryGold : MenuButtonStyle.NeutralSlate;
            }
            else
            {
                _cards[i].Bounds = default;
            }
        }

        float trackH = (VisibleRows * RowPitch) - 8f;
        MenuListScrollbar.ComputeGeometry(listX + ListWidth + 10f, startY, trackH, _servers.Count, VisibleRows, _scrollOffset, out _scrollTrack, out _scrollThumb);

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

        float halfFooter = MathF.Floor((FooterWidth - 12f) * 0.5f);
        // Cancel covers the Delete button, so the second click of a double click deletes nothing.
        _cancelDeleteButton.Bounds = new RectangleF(footerX, row2Y, halfFooter, 34f);
        _confirmDeleteButton.Bounds = new RectangleF(footerX + halfFooter + 12f, row2Y, FooterWidth - halfFooter - 12f, 34f);

        return new RectangleF(listX, bandTop, ListWidth, _backButton.Bounds.Bottom - bandTop);
    }

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        this.CollectProbes();
        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        bool leftDown = mouse.IsButtonDown(MouseButton.Left);
        bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);
        Vector2 mousePos = this.PointerPosition(in mouse);

        if (_mode != BrowserMode.List)
        {
            this.UpdateFormMode(context, kb, mousePos, leftDown, leftPressed, dt);
            return;
        }

        if (_deletingServer is not null)
        {
            this.UpdateDeleteConfirmation(kb, mousePos, leftDown, leftPressed, dt);
            return;
        }

        if (kb.IsKeyPressed(Key.Escape) || _backButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            ChangeTo(context, () => new StartScene(this.Flow));
            return;
        }

        if (_servers.Count > VisibleRows && Math.Abs(mouse.ScrollDelta.Y) > 0.01f)
        {
            _scrollOffset = MenuListScrollbar.StepWheel(mouse.ScrollDelta.Y, _servers.Count, VisibleRows, _scrollOffset);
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

        for (int i = 0; i < _cards.Count; i++)
        {
            _cards[i].IsEnabled = true;
            _cards[i].IsFocused = _focus == i;
            if (i >= _scrollOffset && i < _scrollOffset + VisibleRows && _cards[i].Update(mousePos, leftDown, leftPressed, dt))
            {
                bool isDoubleClick = _clicks.Click(i, this.Elapsed);
                _focus = i;
                this.Flow.SelectedServer = _servers[i];
                if (isDoubleClick)
                {
                    ChangeTo(context, () => new ServerJoinScene(this.Flow));
                    return;
                }
            }
        }

        GameServer? activeServer = _focus >= 0 && _focus < _servers.Count ? _servers[_focus] : this.Flow.SelectedServer;
        bool canEditOrDelete = activeServer is { IsUserAdded: true };
        _joinButton.IsEnabled = activeServer is not null;
        _editButton.IsEnabled = canEditOrDelete;
        _deleteButton.IsEnabled = canEditOrDelete;
        _joinButton.IsFocused = _focus == _servers.Count + JoinSlot;
        _directButton.IsFocused = _focus == _servers.Count + DirectSlot;
        _addButton.IsFocused = _focus == _servers.Count + AddSlot;
        _editButton.IsFocused = _focus == _servers.Count + EditSlot;
        _deleteButton.IsFocused = _focus == _servers.Count + DeleteSlot;
        _refreshButton.IsFocused = _focus == _servers.Count + RefreshSlot;
        _backButton.IsFocused = _focus == _servers.Count;

        bool activate = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter) || kb.IsKeyPressed(Key.Space);
        if (this.Pressed(_joinButton, JoinSlot, activate, mousePos, leftDown, leftPressed, dt) && activeServer is not null)
        {
            this.Flow.SelectedServer = activeServer;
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
            _focus = _servers.Count + CancelDeleteSlot;
            this.SetStatus(GameText.Format("multiplayer.status.confirm_delete", new TextArg("name", DisplayName(activeServer))), isError: true);
            return;
        }

        if (this.Pressed(_refreshButton, RefreshSlot, activate, mousePos, leftDown, leftPressed, dt))
        {
            this.StartProbes();
            return;
        }

        if (activate)
        {
            if (_focus >= 0 && _focus < _servers.Count)
            {
                this.Flow.SelectedServer = _servers[_focus];
                ChangeTo(context, () => new ServerJoinScene(this.Flow));
            }
            else if (_focus == _servers.Count)
            {
                ChangeTo(context, () => new StartScene(this.Flow));
            }
        }
    }

    // A click or Enter/Space on the focused button; the button is updated either way, so its animation runs.
    private bool Pressed(MenuButton button, int slot, bool activate, Vector2 mousePos, bool leftDown, bool leftPressed, float dt)
    {
        bool clicked = button.Update(mousePos, leftDown, leftPressed, dt);
        return clicked || (activate && button.IsEnabled && _focus == _servers.Count + slot);
    }

    private void UpdateDeleteConfirmation(KeyboardSnapshot kb, Vector2 mousePos, bool leftDown, bool leftPressed, float dt)
    {
        if (kb.IsKeyPressed(Key.Tab) || kb.IsKeyPressed(Key.Left) || kb.IsKeyPressed(Key.Right))
        {
            int confirm = _servers.Count + ConfirmDeleteSlot;
            _focus = _focus == confirm ? _servers.Count + CancelDeleteSlot : confirm;
        }

        for (int i = 0; i < _cards.Count; i++)
        {
            _cards[i].IsEnabled = false;
        }

        _joinButton.IsEnabled = false;
        _directButton.IsEnabled = false;
        _addButton.IsEnabled = false;
        _confirmDeleteButton.IsFocused = _focus == _servers.Count + ConfirmDeleteSlot;
        _cancelDeleteButton.IsFocused = _focus == _servers.Count + CancelDeleteSlot;
        bool activate = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter) || kb.IsKeyPressed(Key.Space);
        GameServer server = _deletingServer!;
        if (kb.IsKeyPressed(Key.Escape) || this.Pressed(_cancelDeleteButton, CancelDeleteSlot, activate, mousePos, leftDown, leftPressed, dt))
        {
            _deletingServer = null;
            _focus = Math.Max(0, _servers.IndexOf(server));
            this.SetStatus(string.Empty, isError: false);
        }
        else if (this.Pressed(_confirmDeleteButton, ConfirmDeleteSlot, activate, mousePos, leftDown, leftPressed, dt))
        {
            _deletingServer = null;
            this.RemoveServer(server);
        }
    }

    internal void EnterDirectConnectMode()
    {
        _mode = BrowserMode.DirectConnect;
        _editingServer = null;
        _formFieldFocus = AddressFocus;
        _confirmFormButton.Text = GameText.Get("multiplayer.connect");
        _nameField.Text = string.Empty;
        _addressField.Text = $"{this.Flow.SelectedServer.Host}:{this.Flow.SelectedServer.Port.ToString(CultureInfo.InvariantCulture)}";
        this.SetStatus(string.Empty, isError: false);
    }

    internal void EnterAddMode()
    {
        _mode = BrowserMode.AddServer;
        _editingServer = null;
        _formFieldFocus = NameFocus;
        _confirmFormButton.Text = GameText.Get("multiplayer.save");
        _nameField.Text = string.Empty;
        _addressField.Text = string.Empty;
        this.SetStatus(string.Empty, isError: false);
    }

    internal void EnterEditMode(GameServer server)
    {
        ArgumentNullException.ThrowIfNull(server);
        _mode = BrowserMode.EditServer;
        _editingServer = server;
        _formFieldFocus = NameFocus;
        _confirmFormButton.Text = GameText.Get("multiplayer.save");
        _nameField.Text = server.Name;
        _addressField.Text = $"{server.Host}:{server.Port.ToString(CultureInfo.InvariantCulture)}";
        this.SetStatus(string.Empty, isError: false);
    }

    internal bool TrySubmitForm(SceneContext? context, string? overrideName = null, string? overrideAddress = null)
    {
        string rawAddress = overrideAddress ?? _addressField.Text;
        if (!TryParseAddress(rawAddress, out string host, out ushort port))
        {
            this.SetStatus(GameText.Get("login.error.invalid_gateway"), isError: true);
            return false;
        }

        if (_mode == BrowserMode.DirectConnect)
        {
            this.Flow.SelectedServer = this.Flow.Servers.Find(host, port) ?? new GameServer(ServerDirectory.CustomId, string.Empty, host, port);
            if (context is not null)
            {
                ChangeTo(context, () => new ServerJoinScene(this.Flow));
            }

            return true;
        }

        string serverName = (overrideName ?? _nameField.Text).Trim();
        if (serverName.Length == 0)
        {
            serverName = host;
        }

        GameServer saved;
        try
        {
            saved = _mode == BrowserMode.EditServer && _editingServer is not null
                ? this.Flow.Servers.UpdateUserServer(_editingServer, serverName, host, port)
                : this.Flow.Servers.AddUserServer(serverName, host, port);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            this.ReportSaveFailure(ex);
            return false;
        }

        this.Flow.SelectedServer = saved;
        _mode = BrowserMode.List;
        _editingServer = null;
        this.ReloadServerList();
        this.StartProbes();
        this.SetStatus(string.Empty, isError: false);
        return true;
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

        if (this.Flow.SelectedServer == server && this.Flow.Servers.Servers.Count > 0)
        {
            this.Flow.SelectedServer = this.Flow.Servers.Servers[0];
        }

        this.ReloadServerList();
        this.StartProbes();
    }

    private void ReportSaveFailure(Exception ex)
    {
        Console.Error.WriteLine($"[Servers] Could not write the server list: {ex.Message}");
        this.SetStatus(GameText.Get("multiplayer.status.save_failed"), isError: true);
    }

    private void UpdateFormMode(SceneContext context, KeyboardSnapshot kb, Vector2 mousePos, bool leftDown, bool leftPressed, float dt)
    {
        bool showName = _mode is BrowserMode.AddServer or BrowserMode.EditServer;
        bool enter = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        bool activate = enter || kb.IsKeyPressed(Key.Space);
        if (kb.IsKeyPressed(Key.Tab))
        {
            int step = kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight) ? FormFocusCount - 1 : 1;
            do
            {
                _formFieldFocus = (_formFieldFocus + step) % FormFocusCount;
            }
            while (!showName && _formFieldFocus == NameFocus);
        }

        bool cancel = _cancelFormButton.Update(mousePos, leftDown, leftPressed, dt);
        if (kb.IsKeyPressed(Key.Escape) || cancel || (activate && _formFieldFocus == CancelFocus))
        {
            _mode = BrowserMode.List;
            _editingServer = null;
            this.SetStatus(string.Empty, isError: false);
            return;
        }

        if (leftPressed)
        {
            if (showName && _nameField.Bounds.Contains(mousePos))
            {
                _formFieldFocus = NameFocus;
            }
            else if (_addressField.Bounds.Contains(mousePos))
            {
                _formFieldFocus = AddressFocus;
            }
        }

        _nameField.IsFocused = showName && _formFieldFocus == NameFocus;
        _addressField.IsFocused = _formFieldFocus == AddressFocus;
        _confirmFormButton.IsFocused = _formFieldFocus == SaveFocus;
        _cancelFormButton.IsFocused = _formFieldFocus == CancelFocus;
        if (showName)
        {
            _nameField.Update(dt, mousePos, leftPressed: false);
        }

        _addressField.Update(dt, mousePos, leftPressed: false);
        bool submit = enter || (activate && _formFieldFocus == SaveFocus);
        if (_confirmFormButton.Update(mousePos, leftDown, leftPressed, dt) || submit)
        {
            _ = this.TrySubmitForm(context);
        }
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (_mode != BrowserMode.List)
        {
            if (_mode is BrowserMode.AddServer or BrowserMode.EditServer)
            {
                _nameField.DrawSkin(spriteBatch, skin);
            }

            _addressField.DrawSkin(spriteBatch, skin);
            _confirmFormButton.DrawSkin(spriteBatch, skin);
            _cancelFormButton.DrawSkin(spriteBatch, skin);
            return;
        }

        int visibleCount = Math.Min(VisibleRows, Math.Max(0, _servers.Count - _scrollOffset));
        for (int i = 0; i < visibleCount; i++)
        {
            _cards[_scrollOffset + i].DrawSkin(spriteBatch, skin);
        }

        _joinButton.DrawSkin(spriteBatch, skin);
        _directButton.DrawSkin(spriteBatch, skin);
        _addButton.DrawSkin(spriteBatch, skin);
        if (_deletingServer is not null)
        {
            _cancelDeleteButton.DrawSkin(spriteBatch, skin);
            _confirmDeleteButton.DrawSkin(spriteBatch, skin);
            return;
        }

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
            if (_mode is BrowserMode.AddServer or BrowserMode.EditServer)
            {
                _nameField.DrawCursorGeometry(geometry, font);
            }

            _addressField.DrawCursorGeometry(geometry, font);
            _confirmFormButton.DrawOverlay(geometry);
            _cancelFormButton.DrawOverlay(geometry);
            return;
        }

        int visibleCount = Math.Min(VisibleRows, Math.Max(0, _servers.Count - _scrollOffset));
        for (int i = 0; i < visibleCount; i++)
        {
            int idx = _scrollOffset + i;
            MenuButton card = _cards[idx];
            card.DrawOverlay(geometry);
            RectangleF b = card.Bounds;
            RectangleF thumb = new(b.X + 8f, b.Y + 8f, 44f, 44f);
            geometry.FillRectangle(in thumb, UiPalette.SlotFill);
            geometry.DrawRectangle(in thumb, _servers[idx] == this.Flow.SelectedServer ? UiPalette.BorderActive : UiPalette.BorderOuter, 1.5f);
            Vector2 icon = new(thumb.X + (thumb.Width * 0.5f), thumb.Y + (thumb.Height * 0.5f));
            if (_servers[idx] == this.Flow.SelectedServer)
            {
                MenuIcons.DrawCheck(geometry, icon, UiPalette.BorderActive);
            }
            else
            {
                MenuIcons.DrawField(geometry, MenuFieldIcon.Globe, icon, MenuPalette.Icon);
            }

            MenuEmblems.DrawSignal(geometry, b, _status[idx]);
        }

        if (_scrollTrack.Height > 0f)
        {
            geometry.FillRectangle(in _scrollTrack, MenuPalette.MeterTrack);
            geometry.FillRectangle(in _scrollThumb, UiPalette.BorderActive);
        }

        _joinButton.DrawOverlay(geometry);
        _directButton.DrawOverlay(geometry);
        _addButton.DrawOverlay(geometry);
        if (_deletingServer is not null)
        {
            _cancelDeleteButton.DrawOverlay(geometry);
            _confirmDeleteButton.DrawOverlay(geometry);
            return;
        }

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
            if (_mode is BrowserMode.AddServer or BrowserMode.EditServer)
            {
                _nameField.DrawText(spriteBatch, font);
            }

            _addressField.DrawText(spriteBatch, font);
            _confirmFormButton.DrawText(spriteBatch, font);
            _cancelFormButton.DrawText(spriteBatch, font);
            return;
        }

        ColorRgba black = UiPalette.TextOutline;
        int visibleCount = Math.Min(VisibleRows, Math.Max(0, _servers.Count - _scrollOffset));
        for (int i = 0; i < visibleCount; i++)
        {
            int idx = _scrollOffset + i;
            RectangleF b = _cards[idx].Bounds;
            bool selected = _servers[idx] == this.Flow.SelectedServer;
            float textW = b.Width - 68f - 64f;
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, DisplayName(_servers[idx]), new Vector2(b.X + 64f, b.Y + 10f), textW, selected ? UiPalette.TextWarm : UiPalette.TextPrimary, black, 1f);

            ServerStatus status = _status[idx];
            string line = status.QualityKey is { } qualityKey
                ? _statusLines[i].Format("login.server_status.line", new TextArg("status", GameText.Get(status.StatusKey)), new TextArg("quality", GameText.Get(qualityKey)))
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
        if (_deletingServer is not null)
        {
            _cancelDeleteButton.DrawText(spriteBatch, font);
            _confirmDeleteButton.DrawText(spriteBatch, font);
            return;
        }

        _editButton.DrawText(spriteBatch, font);
        _deleteButton.DrawText(spriteBatch, font);
        _refreshButton.DrawText(spriteBatch, font);
        _backButton.DrawText(spriteBatch, font);
    }

    /// <inheritdoc/>
    protected override void OnCharacter(char ch)
    {
        if (_mode == BrowserMode.List)
        {
            return;
        }

        if (_mode is BrowserMode.AddServer or BrowserMode.EditServer)
        {
            _ = _nameField.AppendChar(ch);
        }

        _ = _addressField.AppendChar(ch);
    }

    /// <inheritdoc/>
    protected override void OnBackspace()
    {
        if (_mode == BrowserMode.List)
        {
            return;
        }

        if (_mode is BrowserMode.AddServer or BrowserMode.EditServer)
        {
            _nameField.Backspace();
        }

        _addressField.Backspace();
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.StopProbes();
        }

        base.Dispose(disposing);
    }

    private void ReloadServerList()
    {
        _servers.Clear();
        _cards.Clear();
        _status.Clear();
        _probes.Clear();
        IReadOnlyList<GameServer> servers = this.Flow.Servers.Servers;
        _focus = 0;
        for (int i = 0; i < servers.Count; i++)
        {
            _servers.Add(servers[i]);
            MenuButton btn = new(string.Empty);
            this.AttachSounds(btn);
            _cards.Add(btn);
            _status.Add(ServerStatus.Checking);
            _probes.Add(null);
            if (servers[i] == this.Flow.SelectedServer)
            {
                _focus = i;
            }
        }

        this.EnsureFocusedVisible();
    }

    // Up and Down stay on the list and Back; from a footer button they return to it.
    private void MoveFocus(int step)
    {
        int count = _servers.Count + 1;
        _focus = _focus >= count
            ? step > 0 ? 0 : Math.Max(0, _servers.Count - 1)
            : (((_focus + step) % count) + count) % count;
        if (_focus >= 0 && _focus < _servers.Count)
        {
            this.Flow.SelectedServer = _servers[_focus];
            this.EnsureFocusedVisible();
        }
    }

    // The list is one Tab stop (Up and Down move in it), so the buttons act on the chosen server. Then the footer as
    // it reads, skipping the disabled ones; Back comes last.
    private void TabFocus(int step)
    {
        int back = _servers.Count;
        const int count = RefreshSlot + 2;
        int position = _focus < back ? 0 : _focus == back ? count - 1 : _focus - back;
        bool editable = this.Flow.SelectedServer.IsUserAdded;
        do
        {
            position = (position + step + count) % count;
        }
        while ((position == 0 && back == 0) || (!editable && position is EditSlot or DeleteSlot));

        _focus = position == 0 ? Math.Max(0, _servers.IndexOf(this.Flow.SelectedServer)) : position == count - 1 ? back : back + position;
        this.EnsureFocusedVisible();
    }

    private void EnsureFocusedVisible()
    {
        if (_focus < 0 || _focus >= _servers.Count)
        {
            return;
        }

        _scrollOffset = MenuListScrollbar.EnsureVisible(_focus, _servers.Count, VisibleRows, _scrollOffset);
    }

    private void StartProbes()
    {
        this.StopProbes();
        _probing = new CancellationTokenSource();
        for (int i = 0; i < _servers.Count; i++)
        {
            _status[i] = ServerStatus.Checking;
            _probes[i] = this.Flow.Probe.ProbeAsync(_servers[i], _probing.Token);
        }
    }

    private void CollectProbes()
    {
        for (int i = 0; i < _servers.Count; i++)
        {
            if (_probes[i] is not { IsCompleted: true } probe)
            {
                continue;
            }

            _probes[i] = null;
            if (probe.IsFaulted && probe.Exception is { } ex)
            {
                _ = ex;
            }

            _status[i] = ServerStatus.FromProbe(probe.IsCompletedSuccessfully ? probe.Result : null);
        }
    }

    private void StopProbes()
    {
        _probing?.Cancel();
        _probing?.Dispose();
        _probing = null;
    }
}
