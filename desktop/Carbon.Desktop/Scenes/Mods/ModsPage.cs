// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Menu.ModPacks;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes.Mods;

/// <summary>
/// The page of the resource packs in two columns, available and chosen, with a search box over them (ADR-071).
/// </summary>
internal sealed class ModsPage : IMenuPage, IDisposable
{
    // Tab order: the search box, the two columns, then the footer as it reads.
    private const int SearchStop = 0;
    private const int AvailableStop = 1;
    private const int ChosenStop = 2;
    private const int OpenFolderStop = 3;
    private const int RefreshStop = 4;
    private const int DoneStop = 5;
    private const int NoStop = -1;

    private readonly Func<GameScene> _back;
    private readonly ModPackChoice _choice;
    private readonly PackFolder _folder;
    private readonly ModPackBoard _board;
    private readonly IUiSoundSink? _sounds;
    private readonly Action<MenuStatus> _status;

    private readonly MenuTextField _searchField = new(
        string.Empty,
        GameText.Get("settings.mods_search_hint"),
        string.Empty,
        isPassword: false,
        maxLength: 48);

    private readonly MenuButton _openFolderButton = new(GameText.Get("settings.mods_open_folder"), MenuButtonStyle.Secondary);
    private readonly MenuButton _refreshButton = new(GameText.Get("settings.mods_refresh"), MenuButtonStyle.Secondary);
    private readonly MenuButton _doneButton = new(GameText.Get("settings.done"), MenuButtonStyle.Primary);

    private int _button = NoStop;
    private float _elapsed;
    private Vector2 _lastMousePos = new(-1000f, -1000f);

    public ModsPage(
        DesktopOptions options,
        IWorldSession session,
        EffectiveModAssets assets,
        IUiSoundSink? sounds,
        Action<MenuStatus> status,
        Func<GameScene> back)
    {
        _choice = new ModPackChoice(options, session, assets, status);
        _folder = new PackFolder(options);
        _sounds = sounds;
        _status = status ?? throw new ArgumentNullException(nameof(status));
        _back = back ?? throw new ArgumentNullException(nameof(back));
        _searchField.IsFocused = true;
        _board = new ModPackBoard(_choice.State, this.PlayClickSound);
        _openFolderButton.Sounds = sounds;
        _refreshButton.Sounds = sounds;
        _doneButton.Sounds = sounds;
        _choice.Load();
        _board.Relist(_searchField.Text);
        _choice.SayLeftOut();
    }

    /// <summary>Gets or sets the device pack icons are loaded on.</summary>
    public IGraphicsDevice? Device
    {
        get => _board.Device;
        set => _board.Device = value;
    }

    /// <summary>Gets the two columns (for tests).</summary>
    internal ModPackBoard Board => _board;

    internal RectangleF DoneButtonBounds => _doneButton.Bounds;

    /// <inheritdoc/>
    public string Title => GameText.Get("settings.mods_title");

    /// <inheritdoc/>
    public float BandTop => 104f;

    /// <inheritdoc/>
    public float BandInset => 104f;

    /// <inheritdoc/>
    public RectangleF Layout(int width, float bandTop, float bandBottom)
    {
        float sideMargin = MathF.Max(64f, (width - 1060f) * 0.5f);
        float totalW = width - (sideMargin * 2f);
        float colGap = 28f;
        float colW = (totalW - colGap) * 0.5f;
        float leftX = sideMargin;
        float rightX = sideMargin + colW + colGap;

        float searchW = MathF.Min(460f, totalW * 0.55f);
        _searchField.Bounds = new RectangleF((width - searchW) * 0.5f, 54f, searchW, 34f);

        _board.Layout(leftX, rightX, colW, bandTop, bandBottom);

        float btnY = bandBottom + 24f;
        float btnH = 40f;
        float openW = 228f;
        float refreshW = 148f;
        float doneW = 236f;

        _openFolderButton.Bounds = new RectangleF(leftX, btnY, openW, btnH);
        _refreshButton.Bounds = new RectangleF(leftX + openW + 12f, btnY, refreshW, btnH);
        _doneButton.Bounds = new RectangleF(sideMargin + totalW - doneW, btnY, doneW, btnH);

        return new RectangleF(sideMargin, 14f, totalW, btnY + btnH - 14f);
    }

    /// <inheritdoc/>
    public MenuStep Update(in MenuFrame frame)
    {
        float dt = frame.Dt;
        _elapsed += dt;
        KeyboardSnapshot kb = frame.Keys;
        Vector2 mousePos = frame.Pointer;
        _lastMousePos = mousePos;
        bool leftDown = frame.LeftDown;
        bool leftPressed = frame.LeftPressed;

        _searchField.Update(dt, mousePos, leftPressed);
        if (leftPressed)
        {
            _searchField.IsFocused = _searchField.Bounds.Contains(mousePos);
            _button = NoStop;
            if (_searchField.IsFocused)
            {
                _board.Cursor.Clear();
            }
        }

        _board.Packs.Sync(_searchField.Text);
        _board.Scroll(mousePos, frame.Wheel);

        this.MoveFocus(kb);
        bool enter = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        bool activate = !_searchField.IsFocused && (enter || kb.IsKeyPressed(Key.Space));
        _openFolderButton.IsFocused = _button == OpenFolderStop;
        _refreshButton.IsFocused = _button == RefreshStop;
        _doneButton.IsFocused = _button == DoneStop;

        if (this.Pressed(_openFolderButton, OpenFolderStop, activate, mousePos, leftDown, leftPressed, dt))
        {
            _status(_folder.Open());
            return default;
        }

        if (this.Pressed(_refreshButton, RefreshStop, activate, mousePos, leftDown, leftPressed, dt))
        {
            this.RefreshMods();
            return default;
        }

        if (this.Pressed(_doneButton, DoneStop, activate, mousePos, leftDown, leftPressed, dt) || kb.IsKeyPressed(Key.Escape))
        {
            return this.PersistAndReturn();
        }

        if (activate && _board.Cursor.Column != ModPackColumn.None)
        {
            if (_board.Cursor.Activate())
            {
                this.PlayClickSound();
            }

            return default;
        }

        // Enter with nothing focused leaves, as Done does.
        if (enter && activate && _button == NoStop)
        {
            return this.PersistAndReturn();
        }

        _board.Point(mousePos, leftPressed, leftDown, _elapsed);
        return default;
    }

    // Tab walks the ring; in a column Up and Down move and Left and Right change column. The search box keeps its own keys.
    private void MoveFocus(KeyboardSnapshot kb)
    {
        if (kb.IsKeyPressed(Key.Tab))
        {
            int current = _searchField.IsFocused ? SearchStop : _board.Cursor.Column switch
            {
                ModPackColumn.Available => AvailableStop,
                ModPackColumn.Chosen => ChosenStop,
                ModPackColumn.None or _ => _button,
            };
            int stop = _board.Cursor.Tab(current, kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight), before: 1, after: 3);
            _searchField.IsFocused = stop == SearchStop;
            _button = stop >= OpenFolderStop ? stop : NoStop;
            return;
        }

        if (_searchField.IsFocused)
        {
            return;
        }

        if (_board.Cursor.Arrows(in kb))
        {
            _button = NoStop;
        }
    }

    // A click or Enter/Space on the focused button; the button is updated either way, so its animation runs.
    private bool Pressed(MenuButton button, int stop, bool activate, Vector2 mousePos, bool leftDown, bool leftPressed, float dt)
    {
        bool clicked = button.Update(mousePos, leftDown, leftPressed, dt);
        return clicked || (activate && _button == stop);
    }

    /// <inheritdoc/>
    public void AppendChar(char ch)
    {
        if (_searchField.IsFocused && _searchField.AppendChar(ch))
        {
            _board.Packs.Sync(_searchField.Text);
        }
    }

    /// <inheritdoc/>
    public void Backspace()
    {
        if (_searchField.IsFocused)
        {
            _searchField.Backspace();
            _board.Packs.Sync(_searchField.Text);
        }
    }

    /// <inheritdoc/>
    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _searchField.DrawSkin(spriteBatch, skin);
        _board.DrawSkins(spriteBatch, skin, _lastMousePos);
        _openFolderButton.DrawSkin(spriteBatch, skin);
        _refreshButton.DrawSkin(spriteBatch, skin);
        _doneButton.DrawSkin(spriteBatch, skin);
        _board.DrawIcons(spriteBatch);
    }

    /// <inheritdoc/>
    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, in MenuCanvas canvas)
    {
        _searchField.DrawCursorGeometry(geometry, font);
        _board.DrawMarks(geometry, font, _lastMousePos, canvas.Time);
        _openFolderButton.DrawOverlay(geometry);
        _refreshButton.DrawOverlay(geometry);
        _doneButton.DrawOverlay(geometry);
    }

    /// <inheritdoc/>
    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas)
    {
        _searchField.DrawText(spriteBatch, font);
        _board.DrawTexts(spriteBatch, font);

        _openFolderButton.DrawText(spriteBatch, font);
        _refreshButton.DrawText(spriteBatch, font);
        _doneButton.DrawText(spriteBatch, font);
    }

    private void PlayClickSound() => _sounds?.Click();

    internal void RefreshMods()
    {
        _board.ForgetIcons();
        _choice.Refresh();
        _board.Relist(_searchField.Text);
        _choice.SayLeftOut();
    }

    public void Dispose() => _board.Dispose();

    private MenuStep PersistAndReturn()
    {
        if (_choice.TrySave())
        {
            return MenuStep.To(_back);
        }

        // Stays here with what is really saved; Done again leaves.
        _board.ForgetIcons();
        _board.Relist(_searchField.Text);
        return default;
    }
}
