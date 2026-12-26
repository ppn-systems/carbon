// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using Carbon.Configuration.Modding;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Ui.Controls;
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
    private const float DoubleClickSeconds = 0.35f;

    // Tab order: the search box, the two columns, then the footer as it reads.
    private const int SearchStop = 0;
    private const int AvailableStop = 1;
    private const int ChosenStop = 2;
    private const int OpenFolderStop = 3;
    private const int RefreshStop = 4;
    private const int DoneStop = 5;
    private const int NoStop = -1;

    private static readonly ColorRgba s_headerStripFill = new(14, 19, 29, 232);

    private readonly Func<GameScene> _back;
    private readonly DesktopOptions _options;
    private readonly IWorldSession _session;
    private readonly EffectiveModAssets _assets;
    private readonly IUiSoundSink? _sounds;
    private readonly Action<MenuStatus> _status;
    private readonly SettingsModState _modState = new();
    private readonly ModPackIconCache _iconCache = new();
    private readonly ModPackList _packs;
    private readonly ModPackCursor _cursor;
    private readonly ModPackRowPainter _painter = new(ModPackRowStyle.Screen);
    private readonly ModPackColumnPainter _columns;
    private readonly UiScrollBar _availableBar = new();
    private readonly UiScrollBar _chosenBar = new();
    private readonly CachedText _availHeaderText = new();
    private readonly CachedText _selHeaderText = new();

    private readonly MenuTextField _searchField = new(
        string.Empty,
        GameText.Get("settings.mods_search_hint"),
        string.Empty,
        isPassword: false,
        maxLength: 48);

    private readonly MenuButton _openFolderButton = new(GameText.Get("settings.mods_open_folder"), MenuButtonStyle.Secondary);
    private readonly MenuButton _refreshButton = new(GameText.Get("settings.mods_refresh"), MenuButtonStyle.Secondary);
    private readonly MenuButton _doneButton = new(GameText.Get("settings.done"), MenuButtonStyle.Primary);

    private RectangleF _availableHeaderRect;
    private RectangleF _selectedHeaderRect;
    private RectangleF _availableListRect;
    private RectangleF _selectedListRect;
    private UiRowList _availableList;
    private UiRowList _chosenList;
    private RectangleF _availableScrollTrack;
    private RectangleF _chosenScrollTrack;

    private int _button = NoStop;
    private string? _lastClickedId;
    private float _lastClickTime = -10f;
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
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _assets = assets ?? throw new ArgumentNullException(nameof(assets));
        _sounds = sounds;
        _status = status ?? throw new ArgumentNullException(nameof(status));
        _back = back ?? throw new ArgumentNullException(nameof(back));
        _searchField.IsFocused = true;
        _packs = new ModPackList(_modState);
        _cursor = new ModPackCursor(_packs);
        _columns = new ModPackColumnPainter(_painter, _packs, _cursor);
        _openFolderButton.Sounds = sounds;
        _refreshButton.Sounds = sounds;
        _doneButton.Sounds = sounds;
        this.ReloadMods();
        this.ShowLeftOut();
    }

    /// <summary>Gets or sets the device pack icons are loaded on.</summary>
    public IGraphicsDevice? Device { get; set; }

    /// <summary>Gets current visible item count in Available (for unit testing).</summary>
    internal int AvailableCount => _packs.Available.Count;

    /// <summary>Gets current visible item count in Selected (for unit testing).</summary>
    internal int SelectedCount => _packs.Chosen.Count;

    /// <summary>Gets the list the two columns show (for tests).</summary>
    internal ModPackList Packs => _packs;

    /// <summary>Gets the row the keys act on (for tests).</summary>
    internal ModPackCursor Cursor => _cursor;

    internal RectangleF DoneButtonBounds => _doneButton.Bounds;

    /// <summary>Computes the emblem rectangle for visible slot <paramref name="slot"/> in Available (for tests).</summary>
    internal RectangleF GetAvailableEmblemRect(int slot)
    {
        _ = _availableList.TryGetRect(_availableList.Range.First + slot, out RectangleF row);
        return _painter.Emblem(in row);
    }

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

        _availableHeaderRect = new RectangleF(leftX, bandTop + 12f, colW, 32f);
        _selectedHeaderRect = new RectangleF(rightX, bandTop + 12f, colW, 32f);

        float listTop = bandTop + 50f;
        float listBottom = bandBottom - 28f;
        float listH = listBottom - listTop;

        _availableListRect = new RectangleF(leftX, listTop, colW, listH);
        _selectedListRect = new RectangleF(rightX, listTop, colW, listH);

        _availableList = _painter.Rows(in _availableListRect, _packs.AvailableRows);
        _chosenList = _painter.Rows(in _selectedListRect, _packs.ChosenRows);
        _availableScrollTrack = Track(_availableListRect);
        _chosenScrollTrack = Track(_selectedListRect);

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
                _cursor.Clear();
            }
        }

        _packs.Sync(_searchField.Text);

        if (MathF.Abs(frame.Wheel) > 0.01f)
        {
            ScrollRange? column = _selectedListRect.Contains(mousePos) ? _packs.ChosenRows
                : _availableListRect.Contains(mousePos) ? _packs.AvailableRows
                : null;
            _ = column?.Step(frame.Wheel > 0f ? -1 : 1);
        }

        this.MoveFocus(kb);
        bool enter = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        bool activate = !_searchField.IsFocused && (enter || kb.IsKeyPressed(Key.Space));
        _openFolderButton.IsFocused = _button == OpenFolderStop;
        _refreshButton.IsFocused = _button == RefreshStop;
        _doneButton.IsFocused = _button == DoneStop;

        if (this.Pressed(_openFolderButton, OpenFolderStop, activate, mousePos, leftDown, leftPressed, dt))
        {
            this.OpenPackFolder();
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

        if (activate && _cursor.Column != ModPackColumn.None)
        {
            if (_cursor.Activate())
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

        bool barUsedPointer = _availableBar.HandlePointer(in _availableScrollTrack, _packs.AvailableRows, mousePos, leftPressed, leftDown);
        barUsedPointer |= _chosenBar.HandlePointer(in _chosenScrollTrack, _packs.ChosenRows, mousePos, leftPressed, leftDown);
        if (leftPressed && !barUsedPointer)
        {
            this.HandleListClick(mousePos);
        }

        return default;
    }

    // Tab walks the ring; in a column Up and Down move and Left and Right change column. The search box keeps its own keys.
    private void MoveFocus(KeyboardSnapshot kb)
    {
        if (kb.IsKeyPressed(Key.Tab))
        {
            int current = _searchField.IsFocused ? SearchStop : _cursor.Column switch
            {
                ModPackColumn.Available => AvailableStop,
                ModPackColumn.Chosen => ChosenStop,
                ModPackColumn.None or _ => _button,
            };
            int stop = _cursor.Tab(current, kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight), before: 1, after: 3);
            _searchField.IsFocused = stop == SearchStop;
            _button = stop >= OpenFolderStop ? stop : NoStop;
            return;
        }

        if (_searchField.IsFocused)
        {
            return;
        }

        if (_cursor.Arrows(in kb))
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
            _packs.Sync(_searchField.Text);
        }
    }

    /// <inheritdoc/>
    public void Backspace()
    {
        if (_searchField.IsFocused)
        {
            _searchField.Backspace();
            _packs.Sync(_searchField.Text);
        }
    }

    /// <inheritdoc/>
    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _searchField.DrawSkin(spriteBatch, skin);

        skin.DrawInset(spriteBatch, in _availableHeaderRect, s_headerStripFill, UiPalette.BorderSubtle);
        skin.DrawInset(spriteBatch, in _selectedHeaderRect, s_headerStripFill, UiPalette.BorderSubtle);

        skin.DrawInset(spriteBatch, in _availableListRect, UiPalette.SlotFill, UiPalette.BorderSubtle);
        skin.DrawInset(spriteBatch, in _selectedListRect, UiPalette.SlotFill, UiPalette.BorderSubtle);

        _columns.DrawSkin(spriteBatch, skin, _availableList, _packs.Available, _lastMousePos);
        _columns.DrawSkin(spriteBatch, skin, _chosenList, _packs.Chosen, _lastMousePos);
        _availableBar.Draw(spriteBatch, skin, in _availableScrollTrack, _packs.AvailableRows, _lastMousePos);
        _chosenBar.Draw(spriteBatch, skin, in _chosenScrollTrack, _packs.ChosenRows, _lastMousePos);

        _openFolderButton.DrawSkin(spriteBatch, skin);
        _refreshButton.DrawSkin(spriteBatch, skin);
        _doneButton.DrawSkin(spriteBatch, skin);

        // Icons last, so SpriteBatch does not alternate atlas textures per row.
        _columns.DrawIcons(spriteBatch, _availableList, _packs.Available, _iconCache, this.Device);
        _columns.DrawIcons(spriteBatch, _chosenList, _packs.Chosen, _iconCache, this.Device);
    }

    /// <inheritdoc/>
    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, in MenuCanvas canvas)
    {
        _searchField.DrawCursorGeometry(geometry, font);
        _columns.DrawMarks(geometry, font, _availableList, _packs.Available, _lastMousePos, canvas.Time, _iconCache, this.Device);
        _columns.DrawMarks(geometry, font, _chosenList, _packs.Chosen, _lastMousePos, canvas.Time, _iconCache, this.Device);
        _openFolderButton.DrawOverlay(geometry);
        _refreshButton.DrawOverlay(geometry);
        _doneButton.DrawOverlay(geometry);
    }

    /// <inheritdoc/>
    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas)
    {
        _searchField.DrawText(spriteBatch, font);
        ColorRgba black = UiPalette.TextOutline;

        string availHeader = _availHeaderText.Format(
            "settings.mods_available_header",
            new TextArg("count", _packs.Available.Count));
        string selHeader = _selHeaderText.Format(
            "settings.mods_selected_header",
            new TextArg("count", _packs.Chosen.Count));

        UiText.DrawCenteredText(spriteBatch, font, availHeader, in _availableHeaderRect, UiPalette.TextWarm, black, 0.98f);
        UiText.DrawCenteredText(spriteBatch, font, selHeader, in _selectedHeaderRect, UiPalette.TextWarm, black, 0.98f);

        this.DrawColumnTexts(spriteBatch, font, _availableList, _packs.Available, in _availableListRect, _packs.AvailableEmptyText);
        this.DrawColumnTexts(spriteBatch, font, _chosenList, _packs.Chosen, in _selectedListRect, _packs.ChosenEmptyText);

        _openFolderButton.DrawText(spriteBatch, font);
        _refreshButton.DrawText(spriteBatch, font);
        _doneButton.DrawText(spriteBatch, font);
    }

    private static RectangleF Track(RectangleF column) => new(column.Right - 10f, column.Y + 8f, UiScrollBar.Width, column.Height - 16f);

    private void DrawColumnTexts(
        SpriteBatch spriteBatch, BitmapFont font, UiRowList rows, IReadOnlyList<ModPackRow> packs, in RectangleF column, string emptyText)
    {
        if (packs.Count == 0)
        {
            RectangleF empty = new(column.X + 18f, column.Y + 24f, column.Width - 36f, 60f);
            UiText.DrawCenteredTruncatedText(
                spriteBatch, font, emptyText, in empty, empty.Width - 16f, UiPalette.TextMuted, UiPalette.TextOutline, 0.90f);
            return;
        }

        _columns.DrawTexts(spriteBatch, font, rows, packs);
    }

    private void HandleListClick(Vector2 mousePos)
    {
        if (_availableList.TryHit(mousePos, out int index))
        {
            _ = _availableList.TryGetRect(index, out RectangleF row);
            ModPackRow pack = _packs.Available[index];
            _cursor.Put(pack);
            bool doubleClicked = this.IsDoubleClick(pack.Id);
            if ((_painter.Emblem(in row).Contains(mousePos) || doubleClicked) && _cursor.Activate())
            {
                this.PlayClickSound();
            }

            return;
        }

        if (!_chosenList.TryHit(mousePos, out index) || _packs.Chosen[index].IsLocked)
        {
            return;
        }

        _ = _chosenList.TryGetRect(index, out RectangleF chosenRow);
        ModPackRow chosen = _packs.Chosen[index];
        _cursor.Put(chosen);

        RectangleF emblem = _painter.Emblem(in chosenRow);
        SelectedEmblemAction arrow = ModPackEmblemRenderer.HitTestSelectedEmblem(
            in emblem, mousePos, _packs.CanMoveUp(chosen.Id), _packs.CanMoveDown(chosen.Id));
        bool twice = this.IsDoubleClick(chosen.Id);
        bool changed = arrow is SelectedEmblemAction.MoveLeft || (arrow == SelectedEmblemAction.None && twice)
            ? _cursor.Activate()
            : _packs.Press(chosen.Id, arrow);
        if (changed)
        {
            this.PlayClickSound();
        }
    }

    private bool IsDoubleClick(string id)
    {
        bool twice = string.Equals(_lastClickedId, id, StringComparison.Ordinal) && (_elapsed - _lastClickTime) < DoubleClickSeconds;
        _lastClickedId = id;
        _lastClickTime = _elapsed;
        return twice;
    }

    private void PlayClickSound() => _sounds?.Click();

    internal void RefreshMods()
    {
        _iconCache.Clear();
        _modState.Refresh(
            _options.ResolveEffectiveModsDirectory(),
            _session.ServerModAssets?.ServerMods ?? [],
            _session.IsConnected);
        this.Relist();
        this.ShowLeftOut();
    }

    private void ShowLeftOut()
    {
        IReadOnlyList<ModLeftOut> leftOut = _modState.LeftOut;
        if (leftOut.Count == 0)
        {
            _status(MenuStatus.None);
            return;
        }

        _status(new MenuStatus(LeftOutWording.Describe(leftOut), IsError: true));
    }

    private void ReloadMods()
    {
        _iconCache.Clear();
        _modState.Load(
            _options.ResolveEffectiveModsDirectory(),
            _session.ServerModAssets?.ServerMods ?? [],
            _session.IsConnected);
        this.Relist();
    }

    private void Relist()
    {
        _packs.Sync(_searchField.Text);
        _packs.Rewind();
        _cursor.Clear();
    }

    public void Dispose() => _iconCache.Dispose();

    private void OpenPackFolder()
    {
        try
        {
            string? modsDir = _options.ResolveEffectiveModsDirectory();
            if (string.IsNullOrWhiteSpace(modsDir))
            {
                modsDir = Path.Combine(AppContext.BaseDirectory, ModDirectoryLocator.DefaultFolderName);
            }

            _ = Directory.CreateDirectory(modsDir);
            _ = Process.Start(new ProcessStartInfo
            {
                FileName = modsDir,
                UseShellExecute = true,
            });
            _status(MenuStatus.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            _status(MenuStatus.Failed("settings.mods_folder_error"));
        }
    }

    private MenuStep PersistAndReturn()
    {
        if (_modState.IsDirty)
        {
            if (_options.ResolveEffectiveModsDirectory() is { Length: > 0 } modsDir)
            {
                try
                {
                    ModToggleStore.Save(modsDir, _modState.BuildToggleDocument());
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Stays here with what is really saved; Done again leaves.
                    Console.Error.WriteLine($"[Mods] Could not write the pack choices: {ex.Message}");
                    this.ReloadMods();
                    _status(MenuStatus.Failed("settings.mods_save_failed"));
                    return default;
                }
            }

            _modState.MarkSaved();
            _assets.ReloadLocalModAssets();
        }

        return MenuStep.To(_back);
    }
}
