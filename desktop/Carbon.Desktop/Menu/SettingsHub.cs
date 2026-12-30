// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Settings.Pages;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Menu;

/// <summary>
/// The tiles of the menu's settings screen (ADR-064): a grid of two columns and Done. A tile that changes a setting reads
/// and presses the row of the Options page.
/// </summary>
internal sealed class SettingsHub
{
    private const float GridWidth = 660f;

    private readonly (Func<string> Text, Action Press, MenuButton Button)[] _tiles;
    private readonly MenuButton _done = new(GameText.Get("settings.done"), MenuButtonStyle.Primary);

    public SettingsHub(SettingsDisplayPage display, Action<SettingsPage> open, Action language, Action mods)
    {
        (Func<string>, Action, MenuButton) Tile(Func<string> text, Action press) =>
            (text, press, new MenuButton(string.Empty, MenuButtonStyle.Secondary));
        (Func<string>, Action, MenuButton) Row(string key, SettingRow row, Func<string> value) =>
            Tile(() => GameText.Format(key, new TextArg("value", value())), () => _ = row.Press());

        _tiles =
        [
            Row("options.zoom_tile", display.Zoom, () => display.Zoom.Value),
            Row("options.graphics_tile", display.Quality, () => display.Quality.Value),
            Tile(static () => GameText.Get("options.display_interface"), () => open(SettingsPage.Options)),
            Tile(static () => GameText.Get("options.music_sounds"), () => open(SettingsPage.Audio)),
            Tile(static () => GameText.Get("options.controls"), () => open(SettingsPage.Controls)),
            Tile(static () => GameText.Get("options.language"), language),
            Row("options.ui_scale_tile", display.UiScale, () => display.UiScale.Value),
            Row("options.pixel_art_tile", display.PixelArt, () => SettingsOptionLabels.ToggleOnOffText(display.PixelArt.IsOn)),
            Tile(static () => GameText.Get("options.mods"), mods),
        ];
    }

    /// <summary>Gets the focused tile, the tile count for Done, or -1 before any key.</summary>
    public int Focus { get; private set; } = -1;

    public RectangleF Bounds(int index) => _tiles[index].Button.Bounds;

    public void Refresh()
    {
        foreach ((Func<string> text, _, MenuButton button) in _tiles)
        {
            button.Text = text();
        }

        _done.Text = GameText.Get("settings.done");
    }

    public void AttachSounds(Action<MenuButton> attach)
    {
        attach(_done);
        foreach ((_, _, MenuButton button) in _tiles)
        {
            attach(button);
        }
    }

    public RectangleF Layout(int width, float bandTop, float bandBottom)
    {
        float left = MathF.Floor((width - GridWidth) * 0.5f);
        const float colGap = 20f;
        float colWidth = MathF.Floor((GridWidth - colGap) * 0.5f);
        const float height = 44f;
        const float rowGap = 14f;

        float top = bandTop + 56f;
        this.Line(0, left, top, colWidth, colGap, height);
        top += height + 34f;
        for (int row = 0; row < 3; row++)
        {
            this.Line(2 + (row * 2), left, top + (row * (height + rowGap)), colWidth, colGap, height);
        }

        _tiles[8].Button.Bounds = new RectangleF(left, top + (3 * (height + rowGap)), GridWidth, height);
        _done.Bounds = new RectangleF(MathF.Floor((width - 260f) * 0.5f), bandBottom + 18f, 260f, 40f);
        return new RectangleF(left, bandTop, GridWidth, _done.Bounds.Bottom - bandTop);
    }

    /// <summary>
    /// Gives a frame to the tiles; <see langword="true"/> when Done was taken. <paramref name="step"/> moves the keyboard
    /// focus, <paramref name="activate"/> presses what has it.
    /// </summary>
    public bool Update(Vector2 pointer, bool leftDown, bool leftPressed, int step, bool activate, float dt)
    {
        if (step != 0)
        {
            int count = _tiles.Length + 1;
            this.Focus = this.Focus < 0 ? (step > 0 ? 0 : count - 1) : (this.Focus + step + count) % count;
        }

        _done.IsFocused = this.Focus == _tiles.Length;
        for (int i = 0; i < _tiles.Length; i++)
        {
            _tiles[i].Button.IsFocused = this.Focus == i;
        }

        if (_done.Update(pointer, leftDown, leftPressed, dt) || (activate && _done.IsFocused))
        {
            return true;
        }

        for (int i = 0; i < _tiles.Length; i++)
        {
            if (_tiles[i].Button.Update(pointer, leftDown, leftPressed, dt) || (activate && this.Focus == i))
            {
                _tiles[i].Press();
                this.Refresh();
                break;
            }
        }

        return false;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        foreach ((_, _, MenuButton button) in _tiles)
        {
            button.DrawSkin(spriteBatch, skin);
        }

        _done.DrawSkin(spriteBatch, skin);
    }

    public void DrawGeometry(GeometryBatch geometry)
    {
        foreach ((_, _, MenuButton button) in _tiles)
        {
            button.DrawOverlay(geometry);
        }

        _done.DrawOverlay(geometry);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font)
    {
        foreach ((_, _, MenuButton button) in _tiles)
        {
            button.DrawText(spriteBatch, font);
        }

        _done.DrawText(spriteBatch, font);
    }

    private void Line(int first, float left, float top, float colWidth, float colGap, float height)
    {
        _tiles[first].Button.Bounds = new RectangleF(left, top, colWidth, height);
        _tiles[first + 1].Button.Bounds = new RectangleF(left + colWidth + colGap, top, GridWidth - colWidth - colGap, height);
    }
}
