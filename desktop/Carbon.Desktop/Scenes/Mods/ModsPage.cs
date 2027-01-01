// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Audio;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Connection;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Settings.Mods;
using Carbon.App.Ui.Menu.Widgets;
using Carbon.App.Ui.Skin;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Menu.ModPacks;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Scenes.Mods;

/// <summary>
/// The page of the resource packs in two columns, available and chosen, with a search box over them (ADR-071).
/// </summary>
internal sealed class ModsPage : IMenuPage, IDisposable
{
    private readonly Func<GameScene> _back;
    private readonly ModChoice _choice = new();
    private readonly ModChoiceStore _store;
    private readonly ModPackBoard _board;
    private readonly IUiSoundSink? _sounds;
    private readonly Action<MenuStatus> _status;
    private readonly ModsControls _controls;

    private readonly MenuTextField _searchField = new(
        string.Empty,
        GameText.Get("settings.mods_search_hint"),
        string.Empty,
        isPassword: false,
        maxLength: 48)
    {
        Icon = MenuFieldIcon.Search,
    };

    private float _elapsed;
    private Vector2 _lastMousePos = new(-1000f, -1000f);

    public ModsPage(
        PathOptions options,
        IConnectionStatus connection,
        IServerModAssetSource server,
        EffectiveModAssets assets,
        IUiSoundSink? sounds,
        Action<MenuStatus> status,
        Func<GameScene> back)
    {
        ArgumentNullException.ThrowIfNull(assets);
        _store = new ModChoiceStore(options, connection, server, assets.ReloadLocalModAssets);
        _sounds = sounds;
        _status = status ?? throw new ArgumentNullException(nameof(status));
        _back = back ?? throw new ArgumentNullException(nameof(back));
        _searchField.IsFocused = true;
        _board = new ModPackBoard(_choice, this.PlayClickSound);
        _controls = new ModsControls(_searchField, _board.Packs, _board.Cursor, sounds);
        _store.Load(_choice);
        _board.Relist(_searchField.Text);
        this.SayLeftOut();
    }

    /// <summary>Gets what opens the folder of the packs; <see langword="null"/> in tests and tools.</summary>
    public Func<MenuStatus>? OpenFolder { get; init; }

    /// <summary>Gets or sets the device pack icons are loaded on.</summary>
    public IGraphicsDevice? Device
    {
        get => _board.Device;
        set => _board.Device = value;
    }

    /// <summary>Gets the two columns (for tests).</summary>
    internal ModPackBoard Board => _board;

    internal RectangleF DoneButtonBounds => _controls.DoneBounds;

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
        _searchField.Bounds = new RectangleF((width - searchW) * 0.5f, 60f, searchW, 34f);

        _board.Layout(leftX, rightX, colW, bandTop, bandBottom);

        float buttonsTop = bandBottom + 24f;
        _controls.Layout(leftX, sideMargin + totalW, buttonsTop);
        return new RectangleF(sideMargin, 14f, totalW, buttonsTop + 40f - 14f);
    }

    /// <inheritdoc/>
    public MenuStep Update(in MenuFrame frame)
    {
        _elapsed += frame.Dt;
        KeyboardSnapshot kb = frame.Keys;
        Vector2 mousePos = frame.Pointer;
        _lastMousePos = mousePos;
        bool leftPressed = frame.LeftPressed;
        _searchField.Update(frame.Dt, mousePos, leftPressed);
        if (leftPressed)
        {
            _searchField.IsFocused = _searchField.Bounds.Contains(mousePos);
            _controls.LeaveButtons();
            if (_searchField.IsFocused)
            {
                _board.Cursor.Clear();
            }
        }

        _board.Packs.Sync(_searchField.Text);
        _board.Scroll(mousePos, frame.Wheel);

        _controls.Move(in kb, frame.Shift);
        bool enter = frame.Enter;
        bool activate = !_searchField.IsFocused && frame.Activate;
        ModsStop? pressed = _controls.Update(in frame, activate);
        if (pressed == ModsStop.OpenFolder)
        {
            _status(this.OpenFolder?.Invoke() ?? MenuStatus.Failed("settings.mods_folder_error"));
            return default;
        }

        if (pressed == ModsStop.Refresh)
        {
            this.RefreshMods();
            return default;
        }

        if (pressed == ModsStop.Done || kb.IsKeyPressed(Key.Escape))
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
        if (enter && activate && !_controls.OnButton)
        {
            return this.PersistAndReturn();
        }

        _board.Point(mousePos, leftPressed, frame.LeftDown, _elapsed);
        return default;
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
        _controls.DrawSkins(spriteBatch, skin);
        _board.DrawIcons(spriteBatch);
    }

    /// <inheritdoc/>
    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, in MenuCanvas canvas)
    {
        _searchField.DrawCursorGeometry(geometry, font);
        _board.DrawMarks(geometry, font, _lastMousePos, canvas.Time);
        _controls.DrawOverlays(geometry);
    }

    /// <inheritdoc/>
    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas)
    {
        _searchField.DrawText(spriteBatch, font);
        _board.DrawTexts(spriteBatch, font);
        _controls.DrawTexts(spriteBatch, font);
    }

    private void PlayClickSound() => _sounds?.Click();

    internal void RefreshMods()
    {
        _board.ForgetIcons();
        _store.Refresh(_choice);
        _board.Relist(_searchField.Text);
        this.SayLeftOut();
    }

    public void Dispose() => _board.Dispose();

    // Names the packs that were left out, or clears the status when none were.
    private void SayLeftOut() =>
        _status(_choice.LeftOut.Count == 0 ? MenuStatus.None : new MenuStatus(LeftOutWording.Describe(_choice.LeftOut), IsError: true));

    private MenuStep PersistAndReturn()
    {
        if (_store.TrySave(_choice))
        {
            return MenuStep.To(_back);
        }

        _status(MenuStatus.Failed("settings.mods_save_failed"));
        // Stays here with what is really saved; Done again leaves.
        _board.ForgetIcons();
        _board.Relist(_searchField.Text);
        return default;
    }
}
