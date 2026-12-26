// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Base;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes.Language;

/// <summary>
/// The page of the languages (ADR-064): a search box, the list and a Done button back to the caller. A pick is taken at
/// once, glyphs and fonts with it.
/// </summary>
internal sealed class LanguagePage : IMenuPage
{
    private const float ListWidth = 520f;

    private readonly LanguageSelection _selection;
    private readonly Func<GameScene> _back;
    private readonly MenuListView _list;
    private readonly MenuTextField _searchField = new(
        string.Empty,
        GameText.Get("menu.language.search_hint"),
        string.Empty,
        isPassword: false,
        maxLength: 32)
    {
        Icon = MenuFieldIcon.Globe,
    };

    private readonly MenuButton _doneButton = new(GameText.Get("settings.done"), MenuButtonStyle.Primary);
    private Stop _focus = Stop.List;
    private string _lastQuery = string.Empty;
    private float _noteTop;

    public LanguagePage(LanguageSelection selection, IUiSoundSink? sounds, Func<GameScene> back)
    {
        _selection = selection ?? throw new ArgumentNullException(nameof(selection));
        _back = back ?? throw new ArgumentNullException(nameof(back));
        _list = new MenuListView(visibleRows: 6, rowHeight: 44f, rowPitch: 52f, sounds);
        _doneButton.Sounds = sounds;
        this.Search();
    }

    private enum Stop
    {
        Search,
        List,
        Done,
    }

    /// <summary>Gets the languages listed and the marked one.</summary>
    internal LanguageSelection Selection => _selection;

    /// <summary>Gets the search box.</summary>
    internal MenuTextField SearchField => _searchField;

    /// <summary>Gets where the Done button is.</summary>
    internal RectangleF DoneButtonBounds => _doneButton.Bounds;

    /// <inheritdoc/>
    public string Title => GameText.Get("menu.language.header");

    /// <inheritdoc/>
    public float BandTop => 108f;

    /// <inheritdoc/>
    public float BandInset => 104f;

    /// <inheritdoc/>
    public RectangleF Layout(int width, float bandTop, float bandBottom)
    {
        const float searchWidth = 460f;
        const float doneWidth = 240f;
        _searchField.Bounds = new RectangleF(MathF.Floor((width - searchWidth) * 0.5f), 54f, searchWidth, 38f);
        float listX = MathF.Floor((width - ListWidth) * 0.5f);
        _list.Layout(listX, bandTop + 18f, ListWidth);
        _doneButton.Bounds = new RectangleF(MathF.Floor((width - doneWidth) * 0.5f), bandBottom + 28f, doneWidth, 38f);
        _noteTop = bandBottom + 4f;
        return new RectangleF(listX, bandTop, ListWidth, _doneButton.Bounds.Bottom - bandTop);
    }

    /// <inheritdoc/>
    public MenuStep Update(in MenuFrame frame)
    {
        // In the search Space is a letter; everywhere else it does what Enter does.
        bool activate = frame.Enter || (frame.Activate && !_searchField.IsFocused);
        _doneButton.IsFocused = _focus == Stop.Done;
        if (frame.Keys.IsKeyPressed(Key.Escape) ||
            _doneButton.Update(frame.Pointer, frame.LeftDown, frame.LeftPressed, frame.Dt) ||
            (activate && _focus == Stop.Done))
        {
            _selection.Leave();
            return MenuStep.To(_back);
        }

        if (frame.LeftPressed)
        {
            this.FocusOn(_searchField.Bounds.Contains(frame.Pointer) ? Stop.Search : Stop.List);
        }

        if (frame.Keys.IsKeyPressed(Key.Tab))
        {
            this.Tab(reverse: frame.Shift);
        }

        _searchField.Update(frame.Dt, frame.Pointer, leftPressed: false);
        if (!string.Equals(_lastQuery, _searchField.Text, StringComparison.Ordinal))
        {
            _lastQuery = _searchField.Text;
            this.Search();
        }

        _list.Wheel(frame.Wheel);
        this.Arrows(in frame);
        if (_list.Click(in frame) is { } click)
        {
            _selection.Marked = click.Index;
            this.SelectLocale(_selection.Listed[click.Index]);
            return default;
        }

        if (activate && _selection.Listed.Count > 0)
        {
            this.SelectLocale(_selection.Listed[_searchField.IsFocused ? 0 : _selection.Marked]);
        }

        return default;
    }

    /// <summary>Takes <paramref name="locale"/> into use at once and words the page in it.</summary>
    internal void SelectLocale(LocaleInfo locale)
    {
        if (_selection.Take(locale))
        {
            _doneButton.Text = GameText.Get("settings.done");
            _searchField.Placeholder = GameText.Get("menu.language.search_hint");
        }
    }

    /// <inheritdoc/>
    public void AppendChar(char ch) => _ = _searchField.AppendChar(ch);

    /// <inheritdoc/>
    public void Backspace() => _searchField.Backspace();

    /// <inheritdoc/>
    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _searchField.DrawSkin(spriteBatch, skin);
        int inUse = -1;
        for (int i = 0; i < _selection.Listed.Count; i++)
        {
            if (LanguageSelection.IsInUse(_selection.Listed[i]))
            {
                inUse = i;
                break;
            }
        }

        _list.DrawSkins(spriteBatch, skin, inUse);
        _doneButton.DrawSkin(spriteBatch, skin);
    }

    /// <inheritdoc/>
    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, in MenuCanvas canvas)
    {
        _searchField.DrawCursorGeometry(geometry, font);
        for (int i = _list.First; i < _list.End; i++)
        {
            RectangleF row = _list.Row(i);
            if (LanguageSelection.IsInUse(_selection.Listed[i]))
            {
                MenuIcons.DrawCheck(geometry, new Vector2(row.X + 24f, row.Y + (row.Height * 0.5f)), UiPalette.BorderActive);
            }

            _list.DrawFocus(geometry, i, _focus == Stop.List && i == _selection.Marked, canvas.Time);
        }

        _doneButton.DrawOverlay(geometry);
    }

    /// <inheritdoc/>
    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas)
    {
        _searchField.DrawText(spriteBatch, font);
        ColorRgba black = UiPalette.TextOutline;
        for (int i = _list.First; i < _list.End; i++)
        {
            RectangleF row = _list.Row(i);
            LocaleInfo locale = _selection.Listed[i];
            ColorRgba color = LanguageSelection.IsInUse(locale) ? UiPalette.TextWarm : UiPalette.TextPrimary;
            UiText.DrawCenteredText(spriteBatch, font, locale.NativeName, in row, color, black, 1f);
        }

        RectangleF noteRect = new(0f, _noteTop, canvas.Width, 22f);
        UiText.DrawCenteredText(spriteBatch, font, GameText.Get("menu.language.note"), in noteRect, UiPalette.TextMuted, black, 1f);
        _doneButton.DrawText(spriteBatch, font);
    }

    private void Search()
    {
        _selection.Search(_searchField.Text);
        _list.Restart(_selection.Listed.Count, this.MarkedRow);
    }

    // -1 is no row, which a list of none has.
    private int MarkedRow => _selection.Marked < _selection.Listed.Count ? _selection.Marked : -1;

    private void Arrows(in MenuFrame frame)
    {
        int count = _selection.Listed.Count;
        int step = frame.Keys.IsKeyPressed(Key.Down) ? 1 : frame.Keys.IsKeyPressed(Key.Up) ? count - 1 : 0;
        if (count == 0 || step == 0)
        {
            return;
        }

        this.FocusOn(Stop.List);
        _selection.Marked = (_selection.Marked + step) % count;
        _list.Reveal(_selection.Marked);
    }

    // Search box, every listed language, Done, and round again.
    private void Tab(bool reverse)
    {
        int last = _selection.Listed.Count - 1;
        int stops = _selection.Listed.Count + 2;
        int current = _focus switch
        {
            Stop.Search => 0,
            Stop.Done => stops - 1,
            Stop.List or _ => Math.Clamp(_selection.Marked, 0, Math.Max(0, last)) + 1,
        };
        int next = (current + (reverse ? stops - 1 : 1)) % stops;
        this.FocusOn(next == 0 ? Stop.Search : next == stops - 1 ? Stop.Done : Stop.List);
        if (_focus == Stop.List)
        {
            _selection.Marked = next - 1;
            _list.Reveal(_selection.Marked);
        }
    }

    private void FocusOn(Stop stop)
    {
        _focus = stop;
        _searchField.IsFocused = stop == Stop.Search;
    }
}
