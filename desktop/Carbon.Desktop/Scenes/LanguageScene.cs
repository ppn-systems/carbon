// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Widgets;
using Carbon.Desktop.Rendering.Hud;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Management;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Full-width Language selection screen (ADR-064): displays all available locales inside the spacious 3-band
/// container with live search filter, immediate glyph/font reload on pick, and a Done button back to the caller.
/// </summary>
internal sealed class LanguageScene : MenuScene
{
    private const int VisibleRows = 6;
    private const float RowPitch = 52f;
    private const float ListWidth = 520f;

    private readonly Func<GameScene> _returnFactory;
    private readonly List<LocaleInfo> _filtered = [];
    private readonly List<MenuButton> _rowButtons = [];
    private readonly MenuTextField _searchField = new(
        string.Empty,
        GameText.Get("menu.language.search_hint"),
        string.Empty,
        isPassword: false,
        maxLength: 32)
    {
        Icon = MenuFieldIcon.Globe,
    };
    private readonly MenuButton _doneButton = new(GameText.Get("settings.done"), MenuButtonStyle.SecondaryEmerald);

    private int _selectedIndex;
    private int _scrollOffset;
    private string _lastQuery = string.Empty;

    public LanguageScene(MenuFlow flow, Func<GameScene>? returnFactory = null)
        : base(nameof(LanguageScene), flow, "language")
    {
        _returnFactory = returnFactory ?? (() => new StartScene(this.Flow));
        for (int i = 0; i < VisibleRows; i++)
        {
            _rowButtons.Add(new MenuButton(string.Empty));
        }

        this.RebuildFilteredList();
    }

    /// <summary>Gets the filtered locales currently displayed (tests).</summary>
    internal IReadOnlyList<LocaleInfo> FilteredLocales => _filtered;

    /// <summary>Gets the search input field (tests).</summary>
    internal MenuTextField SearchField => _searchField;

    /// <summary>Gets the Done button bounds (tests).</summary>
    internal RectangleF DoneButtonBounds => _doneButton.Bounds;

    /// <inheritdoc/>
    protected override bool UseFullWidthBandLayout => true;

    /// <inheritdoc/>
    protected override float BandTop => 108f;

    /// <inheritdoc/>
    protected override float BandBottom(int canvasHeight) => canvasHeight - 104f;

    /// <inheritdoc/>
    protected override string? Header => GameText.Get("menu.language.header");

    /// <inheritdoc/>
    protected override string? FooterHint => null;

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        base.Enter(context);
        this.AttachSounds(_doneButton);
        foreach (MenuButton row in _rowButtons)
        {
            this.AttachSounds(row);
        }

        this.RebuildFilteredList();
        _searchField.IsFocused = false;
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height)
    {
        float searchW = 460f;
        _searchField.Bounds = new RectangleF(MathF.Floor((width - searchW) * 0.5f), 54f, searchW, 38f);

        float bandTop = this.BandTop;
        float bandBottom = this.BandBottom(height);
        float listX = MathF.Floor((width - ListWidth) * 0.5f);
        float startY = bandTop + 18f;

        int visibleCount = Math.Min(VisibleRows, Math.Max(0, _filtered.Count - _scrollOffset));
        for (int i = 0; i < VisibleRows; i++)
        {
            if (i < visibleCount)
            {
                int idx = _scrollOffset + i;
                bool active = string.Equals(_filtered[idx].Code, GameText.Current.Language, StringComparison.Ordinal);
                _rowButtons[i].Bounds = new RectangleF(listX, startY + (i * RowPitch), ListWidth, RowPitch - 8f);
                _rowButtons[i].Style = active ? MenuButtonStyle.PrimaryGold : MenuButtonStyle.NeutralSlate;
            }
            else
            {
                _rowButtons[i].Bounds = default;
            }
        }

        float doneW = 240f;
        float doneY = bandBottom + 28f;
        _doneButton.Bounds = new RectangleF(MathF.Floor((width - doneW) * 0.5f), doneY, doneW, 38f);
        return new RectangleF(listX, bandTop, ListWidth, _doneButton.Bounds.Bottom - bandTop);
    }

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        bool leftDown = mouse.IsButtonDown(MouseButton.Left);
        bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);
        Vector2 mousePos = this.PointerPosition(in mouse);

        if (kb.IsKeyPressed(Key.Escape) || _doneButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            ChangeTo(context, _returnFactory);
            return;
        }

        if (leftPressed)
        {
            _searchField.IsFocused = _searchField.Bounds.Contains(mousePos);
        }

        _searchField.Update(dt, mousePos, leftPressed: false);
        if (!string.Equals(_lastQuery, _searchField.Text, StringComparison.Ordinal))
        {
            _lastQuery = _searchField.Text;
            this.RebuildFilteredList();
        }

        if (_filtered.Count > VisibleRows && Math.Abs(mouse.ScrollDelta.Y) > 0.01f)
        {
            int delta = mouse.ScrollDelta.Y > 0 ? -1 : 1;
            _scrollOffset = Math.Clamp(_scrollOffset + delta, 0, Math.Max(0, _filtered.Count - VisibleRows));
        }

        if (_filtered.Count > 0)
        {
            if (kb.IsKeyPressed(Key.Down))
            {
                _selectedIndex = (_selectedIndex + 1) % _filtered.Count;
                this.EnsureSelectedVisible();
            }
            else if (kb.IsKeyPressed(Key.Up))
            {
                _selectedIndex = (_selectedIndex - 1 + _filtered.Count) % _filtered.Count;
                this.EnsureSelectedVisible();
            }
        }

        int visibleCount = Math.Min(VisibleRows, Math.Max(0, _filtered.Count - _scrollOffset));
        for (int i = 0; i < visibleCount; i++)
        {
            int idx = _scrollOffset + i;
            _rowButtons[i].IsFocused = idx == _selectedIndex;
            if (_rowButtons[i].Update(mousePos, leftDown, leftPressed, dt))
            {
                _selectedIndex = idx;
                this.SelectLocale(_filtered[idx]);
                return;
            }
        }

        if (_filtered.Count > 0 && (kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter)))
        {
            if (!_searchField.IsFocused && _selectedIndex >= 0 && _selectedIndex < _filtered.Count)
            {
                this.SelectLocale(_filtered[_selectedIndex]);
            }
            else if (_searchField.IsFocused && _filtered.Count > 0)
            {
                this.SelectLocale(_filtered[0]);
            }
        }
    }

    /// <summary>Applies <paramref name="locale"/> immediately and persists the player's language preference (tests &amp; UI).</summary>
    internal void SelectLocale(LocaleInfo locale)
    {
        ArgumentNullException.ThrowIfNull(locale);
        if (GameText.Current.SetLanguage(locale.Code))
        {
            UiSettings settings = UiSettings.LoadOrDefault();
            settings.Language = GameText.Current.Language;
            settings.Save();
            this.Flow.Ui.ResetFonts();
            _doneButton.Text = GameText.Get("settings.done");
        }
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _searchField.DrawSkin(spriteBatch, skin);
        int visibleCount = Math.Min(VisibleRows, Math.Max(0, _filtered.Count - _scrollOffset));
        for (int i = 0; i < visibleCount; i++)
        {
            _rowButtons[i].DrawSkin(spriteBatch, skin);
        }

        _doneButton.DrawSkin(spriteBatch, skin);
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        _searchField.DrawCursorGeometry(geometry, font);
        int visibleCount = Math.Min(VisibleRows, Math.Max(0, _filtered.Count - _scrollOffset));
        for (int i = 0; i < visibleCount; i++)
        {
            MenuButton row = _rowButtons[i];
            row.DrawOverlay(geometry);
            if (string.Equals(_filtered[_scrollOffset + i].Code, GameText.Current.Language, StringComparison.Ordinal))
            {
                MenuIcons.DrawCheck(geometry, new Vector2(row.Bounds.X + 24f, row.Bounds.Y + (row.Bounds.Height * 0.5f)), UiPalette.BorderActive);
            }
        }

        _doneButton.DrawOverlay(geometry);
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        _searchField.DrawText(spriteBatch, font);
        ColorRgba black = UiPalette.TextOutline;
        int visibleCount = Math.Min(VisibleRows, Math.Max(0, _filtered.Count - _scrollOffset));
        for (int i = 0; i < visibleCount; i++)
        {
            int idx = _scrollOffset + i;
            LocaleInfo locale = _filtered[idx];
            RectangleF b = _rowButtons[i].Bounds;
            bool active = string.Equals(locale.Code, GameText.Current.Language, StringComparison.Ordinal);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, locale.NativeName, in b, active ? UiPalette.TextWarm : UiPalette.TextPrimary, black, 1f);
        }

        RectangleF noteRect = new(0f, this.BandBottom(this.CanvasHeight) + 4f, this.CanvasWidth, 22f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("menu.language.note"), in noteRect, UiPalette.TextMuted, black, 1f);
        _doneButton.DrawText(spriteBatch, font);
    }

    /// <inheritdoc/>
    protected override void OnCharacter(char ch) => _searchField.AppendChar(ch);

    /// <inheritdoc/>
    protected override void OnBackspace() => _searchField.Backspace();

    private void RebuildFilteredList()
    {
        _filtered.Clear();
        string query = _searchField.Text.Trim();
        IReadOnlyList<LocaleInfo> all = GameText.Current.Locales;
        for (int i = 0; i < all.Count; i++)
        {
            LocaleInfo locale = all[i];
            if (query.Length == 0 ||
                locale.NativeName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                locale.Code.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                _filtered.Add(locale);
            }
        }

        _selectedIndex = 0;
        for (int i = 0; i < _filtered.Count; i++)
        {
            if (string.Equals(_filtered[i].Code, GameText.Current.Language, StringComparison.Ordinal))
            {
                _selectedIndex = i;
                break;
            }
        }

        _scrollOffset = 0;
        this.EnsureSelectedVisible();
    }

    private void EnsureSelectedVisible()
    {
        if (_selectedIndex < _scrollOffset)
        {
            _scrollOffset = _selectedIndex;
        }
        else if (_selectedIndex >= _scrollOffset + VisibleRows)
        {
            _scrollOffset = _selectedIndex - VisibleRows + 1;
        }

        _scrollOffset = Math.Clamp(_scrollOffset, 0, Math.Max(0, _filtered.Count - VisibleRows));
    }
}
