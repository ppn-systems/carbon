// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes;

/// <summary>The Direct Connect, Add Server and Edit Server form of <see cref="ServerSelectScene"/>.</summary>
internal sealed class ServerEntryForm
{
    // Tab order of the form. The name exists only for a saved server.
    private const int NameFocus = 0;
    private const int AddressFocus = 1;
    private const int SaveFocus = 2;
    private const int CancelFocus = 3;
    private const int FocusCount = 4;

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
    private readonly MenuButton _confirmButton = new(GameText.Get("multiplayer.save"), MenuButtonStyle.Primary);
    private readonly MenuButton _cancelButton = new(GameText.Get("singleplayer.cancel"), MenuButtonStyle.Secondary);

    private GameServer? _editing;
    private int _focus;

    /// <summary>Gets whether the form connects without saving, so it has no name.</summary>
    public bool IsDirect { get; private set; }

    public MenuButton ConfirmButton => _confirmButton;

    public MenuButton CancelButton => _cancelButton;

    /// <summary>Opens Direct Connect with the address of <paramref name="chosen"/>.</summary>
    public void OpenDirect(GameServer chosen)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        this.Open(isDirect: true, editing: null, AddressFocus, "multiplayer.connect", string.Empty, Address(chosen));
    }

    /// <summary>Opens Add Server with both fields empty.</summary>
    public void OpenAdd() => this.Open(isDirect: false, editing: null, NameFocus, "multiplayer.save", string.Empty, string.Empty);

    /// <summary>Opens Edit Server for <paramref name="server"/>.</summary>
    public void OpenEdit(GameServer server)
    {
        ArgumentNullException.ThrowIfNull(server);
        this.Open(isDirect: false, server, NameFocus, "multiplayer.save", server.Name, Address(server));
    }

    /// <summary>
    /// Returns the server the form names, saving it when it is one to keep, or <see langword="null"/> when the address
    /// is not one. A list that cannot be written throws and changes nothing.
    /// </summary>
    public GameServer? Submit(ServerDirectory servers)
    {
        ArgumentNullException.ThrowIfNull(servers);
        if (!ServerAddress.TryParse(_addressField.Text, out ServerAddress address))
        {
            return null;
        }

        if (this.IsDirect)
        {
            return servers.Find(address.Host, address.Port) ?? new GameServer(ServerDirectory.CustomId, string.Empty, address.Host, address.Port);
        }

        string name = _nameField.Text.Trim();
        if (name.Length == 0)
        {
            name = address.Host;
        }

        return _editing is { } target
            ? servers.UpdateUserServer(target, name, address.Host, address.Port)
            : servers.AddUserServer(name, address.Host, address.Port);
    }

    public RectangleF Layout(int width, float bandTop, float bandBottom)
    {
        const float formW = 520f;
        float fx = MathF.Floor((width - formW) * 0.5f);
        float fieldY = bandTop + 56f;
        if (this.IsDirect)
        {
            _nameField.Bounds = default;
        }
        else
        {
            _nameField.Bounds = new RectangleF(fx, fieldY, formW, 40f);
            fieldY += 94f;
        }

        _addressField.Bounds = new RectangleF(fx, fieldY, formW, 40f);
        float halfW = MathF.Floor((formW - 14f) * 0.5f);
        float btnY = bandBottom + 24f;
        _confirmButton.Bounds = new RectangleF(fx, btnY, halfW, 40f);
        _cancelButton.Bounds = new RectangleF(fx + halfW + 14f, btnY, formW - halfW - 14f, 40f);
        return new RectangleF(fx, bandTop, formW, _confirmButton.Bounds.Bottom - bandTop);
    }

    public MenuFormAction Update(KeyboardSnapshot kb, Vector2 mousePos, bool leftDown, bool leftPressed, float dt)
    {
        bool enter = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        bool activate = enter || kb.IsKeyPressed(Key.Space);
        if (kb.IsKeyPressed(Key.Tab))
        {
            int step = kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight) ? FocusCount - 1 : 1;
            do
            {
                _focus = (_focus + step) % FocusCount;
            }
            while (this.IsDirect && _focus == NameFocus);
        }

        bool cancel = _cancelButton.Update(mousePos, leftDown, leftPressed, dt);
        if (kb.IsKeyPressed(Key.Escape) || cancel || (activate && _focus == CancelFocus))
        {
            return MenuFormAction.Cancel;
        }

        if (leftPressed)
        {
            if (!this.IsDirect && _nameField.Bounds.Contains(mousePos))
            {
                _focus = NameFocus;
            }
            else if (_addressField.Bounds.Contains(mousePos))
            {
                _focus = AddressFocus;
            }
        }

        _nameField.IsFocused = !this.IsDirect && _focus == NameFocus;
        _addressField.IsFocused = _focus == AddressFocus;
        _confirmButton.IsFocused = _focus == SaveFocus;
        _cancelButton.IsFocused = _focus == CancelFocus;
        if (!this.IsDirect)
        {
            _nameField.Update(dt, mousePos, leftPressed: false);
        }

        _addressField.Update(dt, mousePos, leftPressed: false);
        bool submit = enter || (activate && _focus == SaveFocus);
        return _confirmButton.Update(mousePos, leftDown, leftPressed, dt) || submit ? MenuFormAction.Submit : MenuFormAction.None;
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (!this.IsDirect)
        {
            _nameField.DrawSkin(spriteBatch, skin);
        }

        _addressField.DrawSkin(spriteBatch, skin);
        _confirmButton.DrawSkin(spriteBatch, skin);
        _cancelButton.DrawSkin(spriteBatch, skin);
    }

    public void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        if (!this.IsDirect)
        {
            _nameField.DrawCursorGeometry(geometry, font);
        }

        _addressField.DrawCursorGeometry(geometry, font);
        _confirmButton.DrawOverlay(geometry);
        _cancelButton.DrawOverlay(geometry);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (!this.IsDirect)
        {
            _nameField.DrawText(spriteBatch, font);
        }

        _addressField.DrawText(spriteBatch, font);
        _confirmButton.DrawText(spriteBatch, font);
        _cancelButton.DrawText(spriteBatch, font);
    }

    public void AppendChar(char ch)
    {
        _ = _nameField.AppendChar(ch);
        _ = _addressField.AppendChar(ch);
    }

    public void Backspace()
    {
        _nameField.Backspace();
        _addressField.Backspace();
    }

    private static string Address(GameServer server) => $"{server.Host}:{server.Port.ToString(CultureInfo.InvariantCulture)}";

    private void Open(bool isDirect, GameServer? editing, int focus, string confirmKey, string name, string address)
    {
        this.IsDirect = isDirect;
        _editing = editing;
        _focus = focus;
        _confirmButton.Text = GameText.Get(confirmKey);
        _nameField.Text = name;
        _addressField.Text = address;
    }
}
