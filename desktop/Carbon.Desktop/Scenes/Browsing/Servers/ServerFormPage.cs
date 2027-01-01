// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Menu.Browsing.Servers;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Scenes.Browsing.Servers;

/// <summary>The Direct Connect, Add Server and Edit Server page of the server screen.</summary>
internal sealed class ServerFormPage : IMenuPage
{
    private readonly MenuFlow _flow;
    private readonly ServerBrowser _browser;
    private readonly ServerEntry _entry;
    private readonly Action<MenuStatus> _status;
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
    private readonly MenuButton _confirm = new(GameText.Get("multiplayer.save"), MenuButtonStyle.Primary);
    private readonly MenuButton _cancel = new(GameText.Get("singleplayer.cancel"), MenuButtonStyle.Secondary);
    private readonly MenuButtonRing<Stop> _ring;

    public ServerFormPage(MenuFlow flow, ServerBrowser browser, ServerEntry entry, Action<MenuStatus> status)
    {
        _flow = flow;
        _browser = browser;
        _entry = entry;
        _status = status;
        _ring = new MenuButtonRing<Stop>(
            flow.Stage.Audio,
            new(Stop.Name, Show: focused => _nameField.IsFocused = focused && !_entry.IsDirect, Available: () => !_entry.IsDirect),
            new(Stop.Address, Show: focused => _addressField.IsFocused = focused),
            new(Stop.Confirm, _confirm),
            new(Stop.Cancel, _cancel));
    }

    /// <summary>The Tab stops of the page. The name exists only for a server that is saved.</summary>
    internal enum Stop
    {
        Name,
        Address,
        Confirm,
        Cancel,
    }

    public string Title => GameText.Get(_entry.TitleKey);

    public float BandTop => 76f;

    /// <inheritdoc/>
    public float BandInset => PagedMenuScene.PageBandInset;

    /// <summary>Gets the focused stop.</summary>
    internal Stop Focus => _ring.Current;

    internal ServerEntry Entry => _entry;

    /// <summary>Fills the fields with what the form is for.</summary>
    public void Load()
    {
        _ring.Current = _entry.IsDirect ? Stop.Address : Stop.Name;
        _confirm.Text = GameText.Get(_entry.ConfirmKey);
        _nameField.Text = _entry.Name;
        _addressField.Text = _entry.Address;
    }

    public RectangleF Layout(int width, float bandTop, float bandBottom)
    {
        const float formW = 520f;
        float fx = MathF.Floor((width - formW) * 0.5f);
        float fieldY = bandTop + 56f;
        if (_entry.IsDirect)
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
        _confirm.Bounds = new RectangleF(fx, btnY, halfW, 40f);
        _cancel.Bounds = new RectangleF(fx + halfW + 14f, btnY, formW - halfW - 14f, 40f);
        return new RectangleF(fx, bandTop, formW, _confirm.Bounds.Bottom - bandTop);
    }

    // Enter submits from every stop but Cancel.
    public MenuStep Update(in MenuFrame frame)
    {
        if (frame.Keys.IsKeyPressed(Key.Tab))
        {
            _ring.Move(reverse: frame.Shift);
        }

        bool activate = frame.Activate;
        if (_ring.Click(Stop.Cancel, in frame) || frame.Keys.IsKeyPressed(Key.Escape) || (activate && _ring.Is(Stop.Cancel)))
        {
            _status(MenuStatus.None);
            return MenuStep.List;
        }

        if (frame.LeftPressed)
        {
            if (!_entry.IsDirect && _nameField.Bounds.Contains(frame.Pointer))
            {
                _ring.Current = Stop.Name;
            }
            else if (_addressField.Bounds.Contains(frame.Pointer))
            {
                _ring.Current = Stop.Address;
            }
        }

        _ring.Show();
        if (!_entry.IsDirect)
        {
            _nameField.Update(frame.Dt, frame.Pointer, leftPressed: false);
        }

        _addressField.Update(frame.Dt, frame.Pointer, leftPressed: false);
        Stop? pressed = _ring.Update(in frame, activate);
        return pressed == Stop.Confirm || frame.Enter ? this.Submit() : default;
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

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (!_entry.IsDirect)
        {
            _nameField.DrawSkin(spriteBatch, skin);
        }

        _addressField.DrawSkin(spriteBatch, skin);
        _ring.DrawSkins(spriteBatch, skin);
    }

    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, in MenuCanvas canvas)
    {
        if (!_entry.IsDirect)
        {
            _nameField.DrawCursorGeometry(geometry, font);
        }

        _addressField.DrawCursorGeometry(geometry, font);
        _ring.DrawOverlays(geometry);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas)
    {
        if (!_entry.IsDirect)
        {
            _nameField.DrawText(spriteBatch, font);
        }

        _addressField.DrawText(spriteBatch, font);
        _ring.DrawTexts(spriteBatch, font);
    }

    private MenuStep Submit()
    {
        (ServerSubmit result, MenuStatus status) = _browser.Submit(_entry, _nameField.Text, _addressField.Text);
        _status(status);
        return result switch
        {
            ServerSubmit.Join => MenuStep.To(this.Join),
            ServerSubmit.Saved => MenuStep.List,
            ServerSubmit.Refused => default,
            _ => default,
        };
    }

    private ServerJoinScene Join() => new(_flow);
}
