// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Server;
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
    private const float DoubleClickSeconds = 0.40f;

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

    private CancellationTokenSource? _probing;
    private int _focus;
    private int _scrollOffset;
    private BrowserMode _mode = BrowserMode.List;
    private GameServer? _editingServer;
    private int _formFieldFocus;
    private int _lastClickedIndex = -1;
    private float _lastClickTime = -10f;
    private RectangleF _scrollTrack;
    private RectangleF _scrollThumb;

    public ServerSelectScene(MenuFlow flow)
        : base(nameof(ServerSelectScene), flow, "server") =>
        this.ReloadServerList();

    /// <summary>Gets the focused row: a server index, or <see cref="ServerCount"/> for Back (tests).</summary>
    internal int FocusIndex => _focus;

    /// <summary>Gets total listed servers count (tests).</summary>
    internal int ServerCount => _servers.Count;

    /// <summary>Gets the active browser mode (tests).</summary>
    internal BrowserMode Mode => _mode;

    /// <summary>Gets what the card of server <paramref name="index"/> shows (tests).</summary>
    internal ServerStatus StatusOf(int index) => _status[index];

    internal RectangleF JoinButtonBounds => _joinButton.Bounds;

    internal RectangleF DirectButtonBounds => _directButton.Bounds;

    internal RectangleF AddButtonBounds => _addButton.Bounds;

    internal RectangleF EditButtonBounds => _editButton.Bounds;

    internal RectangleF DeleteButtonBounds => _deleteButton.Bounds;

    internal RectangleF RefreshButtonBounds => _refreshButton.Bounds;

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
            _cancelFormButton);
        foreach (MenuButton card in _cards)
        {
            this.AttachSounds(card);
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
        host = string.Empty;
        port = 57207;
        string trimmed = raw?.Trim() ?? string.Empty;
        int colon = trimmed.LastIndexOf(':');
        if (colon > 0)
        {
            if (!ushort.TryParse(trimmed[(colon + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out port) || port == 0)
            {
                return false;
            }

            trimmed = trimmed[..colon].Trim();
        }

        host = trimmed;
        return host.Length > 0 && !host.Contains(' ', StringComparison.Ordinal);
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
            _confirmFormButton.Text = GameText.Get(_mode == BrowserMode.DirectConnect ? "multiplayer.connect" : "multiplayer.save");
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

        if (_servers.Count > VisibleRows)
        {
            float trackH = (VisibleRows * RowPitch) - 8f;
            _scrollTrack = new RectangleF(listX + ListWidth + 10f, startY, 6f, trackH);
            float thumbH = MathF.Max(28f, trackH * VisibleRows / _servers.Count);
            float ratio = _scrollOffset / (float)Math.Max(1, _servers.Count - VisibleRows);
            _scrollThumb = new RectangleF(_scrollTrack.X, startY + ((trackH - thumbH) * ratio), 6f, thumbH);
        }
        else
        {
            _scrollTrack = default;
            _scrollThumb = default;
        }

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

        if (kb.IsKeyPressed(Key.Escape) || _backButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            ChangeTo(context, () => new StartScene(this.Flow));
            return;
        }

        if (_servers.Count > VisibleRows && Math.Abs(mouse.ScrollDelta.Y) > 0.01f)
        {
            int delta = mouse.ScrollDelta.Y > 0 ? -1 : 1;
            _scrollOffset = Math.Clamp(_scrollOffset + delta, 0, Math.Max(0, _servers.Count - VisibleRows));
        }

        bool shift = kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight);
        if (kb.IsKeyPressed(Key.Down) || (kb.IsKeyPressed(Key.Tab) && !shift))
        {
            this.MoveFocus(+1);
        }
        else if (kb.IsKeyPressed(Key.Up) || (kb.IsKeyPressed(Key.Tab) && shift))
        {
            this.MoveFocus(-1);
        }

        for (int i = 0; i < _cards.Count; i++)
        {
            _cards[i].IsFocused = _focus == i;
            if (i >= _scrollOffset && i < _scrollOffset + VisibleRows && _cards[i].Update(mousePos, leftDown, leftPressed, dt))
            {
                bool isDoubleClick = _lastClickedIndex == i && (this.Elapsed - _lastClickTime) <= DoubleClickSeconds;
                _lastClickedIndex = i;
                _lastClickTime = this.Elapsed;
                _focus = i;
                this.Flow.SelectedServer = _servers[i];
                if (isDoubleClick)
                {
                    ChangeTo(context, () => new LoginScene(this.Flow));
                    return;
                }
            }
        }

        GameServer? activeServer = _focus >= 0 && _focus < _servers.Count ? _servers[_focus] : this.Flow.SelectedServer;
        bool canEditOrDelete = activeServer is { IsUserAdded: true };
        _joinButton.IsEnabled = activeServer is not null;
        _editButton.IsEnabled = canEditOrDelete;
        _deleteButton.IsEnabled = canEditOrDelete;
        _backButton.IsFocused = _focus == _servers.Count;

        if (_joinButton.Update(mousePos, leftDown, leftPressed, dt) && activeServer is not null)
        {
            this.Flow.SelectedServer = activeServer;
            ChangeTo(context, () => new LoginScene(this.Flow));
            return;
        }

        if (_directButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            this.EnterDirectConnectMode();
            return;
        }

        if (_addButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            this.EnterAddMode();
            return;
        }

        if (_editButton.Update(mousePos, leftDown, leftPressed, dt) && canEditOrDelete && activeServer is not null)
        {
            this.EnterEditMode(activeServer);
            return;
        }

        if (_deleteButton.Update(mousePos, leftDown, leftPressed, dt) && canEditOrDelete && activeServer is not null)
        {
            this.RemoveServer(activeServer);
            return;
        }

        if (_refreshButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            this.StartProbes();
            return;
        }

        bool enter = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        if (enter || kb.IsKeyPressed(Key.Space))
        {
            if (_focus >= 0 && _focus < _servers.Count)
            {
                this.Flow.SelectedServer = _servers[_focus];
                ChangeTo(context, () => new LoginScene(this.Flow));
            }
            else
            {
                ChangeTo(context, () => new StartScene(this.Flow));
            }
        }
    }

    internal void EnterDirectConnectMode()
    {
        _mode = BrowserMode.DirectConnect;
        _editingServer = null;
        _formFieldFocus = 1;
        _nameField.Text = string.Empty;
        _addressField.Text = $"{this.Flow.SelectedServer.Host}:{this.Flow.SelectedServer.Port.ToString(CultureInfo.InvariantCulture)}";
        this.SetStatus(string.Empty, isError: false);
    }

    internal void EnterAddMode()
    {
        _mode = BrowserMode.AddServer;
        _editingServer = null;
        _formFieldFocus = 0;
        _nameField.Text = string.Empty;
        _addressField.Text = string.Empty;
        this.SetStatus(string.Empty, isError: false);
    }

    internal void EnterEditMode(GameServer server)
    {
        ArgumentNullException.ThrowIfNull(server);
        _mode = BrowserMode.EditServer;
        _editingServer = server;
        _formFieldFocus = 0;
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
                ChangeTo(context, () => new LoginScene(this.Flow));
            }

            return true;
        }

        string serverName = (overrideName ?? _nameField.Text).Trim();
        if (serverName.Length == 0)
        {
            serverName = host;
        }

        GameServer saved = _mode == BrowserMode.EditServer && _editingServer is not null
            ? this.Flow.Servers.UpdateUserServer(_editingServer, serverName, host, port)
            : this.Flow.Servers.AddUserServer(serverName, host, port);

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
        if (!this.Flow.Servers.RemoveUserServer(server))
        {
            return;
        }

        if (this.Flow.SelectedServer == server && this.Flow.Servers.Servers.Count > 0)
        {
            this.Flow.SelectedServer = this.Flow.Servers.Servers[0];
        }

        this.ReloadServerList();
        this.StartProbes();
    }

    private void UpdateFormMode(SceneContext context, KeyboardSnapshot kb, Vector2 mousePos, bool leftDown, bool leftPressed, float dt)
    {
        bool showName = _mode is BrowserMode.AddServer or BrowserMode.EditServer;
        if (kb.IsKeyPressed(Key.Escape) || _cancelFormButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            _mode = BrowserMode.List;
            _editingServer = null;
            this.SetStatus(string.Empty, isError: false);
            return;
        }

        if (showName && kb.IsKeyPressed(Key.Tab))
        {
            _formFieldFocus = _formFieldFocus == 0 ? 1 : 0;
        }

        if (leftPressed)
        {
            if (showName && _nameField.Bounds.Contains(mousePos))
            {
                _formFieldFocus = 0;
            }
            else if (_addressField.Bounds.Contains(mousePos))
            {
                _formFieldFocus = 1;
            }
        }

        _nameField.IsFocused = showName && _formFieldFocus == 0;
        _addressField.IsFocused = !showName || _formFieldFocus == 1;
        if (showName)
        {
            _nameField.Update(dt, mousePos, leftPressed: false);
        }

        _addressField.Update(dt, mousePos, leftPressed: false);
        bool enter = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        if (_confirmFormButton.Update(mousePos, leftDown, leftPressed, dt) || enter)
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

            DrawSignal(geometry, b, _status[idx]);
        }

        if (_scrollTrack.Height > 0f)
        {
            geometry.FillRectangle(in _scrollTrack, MenuPalette.MeterTrack);
            geometry.FillRectangle(in _scrollThumb, UiPalette.BorderActive);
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
            string name = NineSliceUiSkin.TruncateToWidth(font, DisplayName(_servers[idx]), textW, 1f);
            spriteBatch.DrawOutlinedString(font, name, new Vector2(b.X + 64f, b.Y + 10f), selected ? UiPalette.TextWarm : UiPalette.TextPrimary, black, 1, 1f);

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
            spriteBatch.DrawOutlinedString(font, NineSliceUiSkin.TruncateToWidth(font, line, textW, 1f), new Vector2(b.X + 64f, b.Y + 32f), color, black, 1, 1f);
        }

        _joinButton.DrawText(spriteBatch, font);
        _directButton.DrawText(spriteBatch, font);
        _addButton.DrawText(spriteBatch, font);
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

    private static void DrawSignal(GeometryBatch geometry, in RectangleF card, ServerStatus status)
    {
        ColorRgba lit = status.Quality switch
        {
            ConnectionQuality.Excellent or ConnectionQuality.Good => MenuPalette.SuccessText,
            ConnectionQuality.Fair => MenuPalette.WarningText,
            ConnectionQuality.Poor => MenuPalette.ErrorText,
            ConnectionQuality.Unknown => MenuPalette.MeterTrack,
            _ => MenuPalette.MeterTrack,
        };
        float x = card.Right - 50f;
        float baseY = card.Y + (card.Height * 0.5f) + 10f;
        for (int bar = 0; bar < 4; bar++)
        {
            float h = 6f + (bar * 5f);
            geometry.FillRectangle(new RectangleF(x + (bar * 8f), baseY - h, 5f, h), bar < status.Bars ? lit : MenuPalette.MeterTrack);
        }

        if (status.Health == ServerHealth.Unreachable)
        {
            geometry.DrawLine(new Vector2(x - 2f, baseY - 20f), new Vector2(x + 31f, baseY + 1f), MenuPalette.ErrorText, 2f);
        }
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

    private void MoveFocus(int step)
    {
        int count = _servers.Count + 1;
        _focus = (((_focus + step) % count) + count) % count;
        if (_focus >= 0 && _focus < _servers.Count)
        {
            this.Flow.SelectedServer = _servers[_focus];
            this.EnsureFocusedVisible();
        }
    }

    private void EnsureFocusedVisible()
    {
        if (_focus < 0 || _focus >= _servers.Count)
        {
            return;
        }

        if (_focus < _scrollOffset)
        {
            _scrollOffset = _focus;
        }
        else if (_focus >= _scrollOffset + VisibleRows)
        {
            _scrollOffset = _focus - VisibleRows + 1;
        }

        _scrollOffset = Math.Clamp(_scrollOffset, 0, Math.Max(0, _servers.Count - VisibleRows));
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
