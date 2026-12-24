// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes;

/// <summary>The Create New World and Edit World form of <see cref="SingleplayerWorldScene"/>.</summary>
internal sealed class LocalWorldForm
{
    // Tab order of the form. The seed exists only for a new world, and the mode only while it can change.
    private const int NameFocus = 0;
    private const int SeedFocus = 1;
    private const int ModeFocus = 2;
    private const int CheatsFocus = 3;
    private const int ConfirmFocus = 4;
    private const int CancelFocus = 5;
    private const int FocusCount = 6;

    private readonly MenuTextField _nameField = new(
        GameText.Get("singleplayer.field.name"),
        GameText.Get("singleplayer.hint.name"),
        GameText.Get("singleplayer.default_name"),
        isPassword: false,
        maxLength: LocalWorldEntry.MaxNameLength);
    private readonly MenuTextField _seedField = new(
        GameText.Get("singleplayer.field.seed"),
        GameText.Get("singleplayer.hint.seed"),
        string.Empty,
        isPassword: false,
        maxLength: 32);
    private readonly MenuPicker _gameModePicker = new(2);
    private readonly MenuCheckbox _allowCheatsCheckbox = new(GameText.Get("singleplayer.field.allow_cheats"))
    {
        Note = GameText.Get("singleplayer.hint.allow_cheats"),
    };
    private readonly MenuButton _formConfirmButton = new(GameText.Get("singleplayer.create_play"), MenuButtonStyle.SecondaryEmerald);
    private readonly MenuButton _formCancelButton = new(GameText.Get("singleplayer.cancel"), MenuButtonStyle.NeutralSlate);

    private SingleplayerWorldScene.WorldScreenMode _mode = SingleplayerWorldScene.WorldScreenMode.Create;
    private LocalWorldEntry? _editingWorld;
    private int _formFieldFocus;

    /// <summary>What a frame of the form asks the scene to do.</summary>
    public enum FormAction : byte
    {
        None,
        Cancel,
        Submit,
    }

    /// <summary>Gets whether the form edits an existing world rather than creating one.</summary>
    public bool IsEdit => _mode == SingleplayerWorldScene.WorldScreenMode.Edit;

    public MenuTextField NameField => _nameField;

    public MenuTextField SeedField => _seedField;

    public MenuButton ConfirmButton => _formConfirmButton;

    public MenuButton CancelButton => _formCancelButton;

    /// <summary>Gets or sets the chosen world <see cref="GameMode"/> (ignored in Edit mode when Allow Cheats is unchecked).</summary>
    public GameMode SelectedGameMode
    {
        get => _gameModePicker.Index == 1 ? GameMode.Creative : GameMode.Survival;
        set
        {
            if (_mode == SingleplayerWorldScene.WorldScreenMode.Edit && !_allowCheatsCheckbox.IsChecked)
            {
                return;
            }

            _gameModePicker.Index = value == GameMode.Creative ? 1 : 0;
            this.RefreshGameModePickerText();
        }
    }

    /// <summary>Gets or sets the active Allow Cheats toggle state (tests &amp; UI).</summary>
    public bool AllowCheatsChecked
    {
        get => _allowCheatsCheckbox.IsChecked;
        set
        {
            _allowCheatsCheckbox.IsChecked = value;
            if (_mode == SingleplayerWorldScene.WorldScreenMode.Edit)
            {
                _gameModePicker.IsEnabled = value;
                if (!value && _editingWorld is { } target)
                {
                    _gameModePicker.Index = target.DefaultGameMode == GameMode.Creative ? 1 : 0;
                    this.RefreshGameModePickerText();
                }
            }
        }
    }

    /// <summary>Opens the Create New World view (tests &amp; UI).</summary>
    public void OpenCreate()
    {
        _mode = SingleplayerWorldScene.WorldScreenMode.Create;
        _editingWorld = null;
        _formFieldFocus = NameFocus;
        _formConfirmButton.Text = GameText.Get("singleplayer.create_play");
        _nameField.Text = GameText.Get("singleplayer.default_name");
        _seedField.Text = string.Empty;
        _nameField.IsFocused = true;
        _seedField.IsFocused = false;
        _gameModePicker.IsEnabled = true;
        _gameModePicker.Index = 0;
        this.RefreshGameModePickerText();
        _allowCheatsCheckbox.IsChecked = false;
        _allowCheatsCheckbox.IsFocused = false;
    }

    /// <summary>Opens Create New World pre-filled with the selected world's name copy and seed (tests &amp; UI).</summary>
    public void OpenRecreate(LocalWorldEntry source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _mode = SingleplayerWorldScene.WorldScreenMode.Create;
        _editingWorld = null;
        _formFieldFocus = NameFocus;
        _formConfirmButton.Text = GameText.Get("singleplayer.create_play");
        _nameField.Text = GameText.Format("singleplayer.copy_name", new TextArg("name", source.Name));
        _seedField.Text = source.Seed.ToString(CultureInfo.InvariantCulture);
        _nameField.IsFocused = true;
        _seedField.IsFocused = false;
        _gameModePicker.IsEnabled = true;
        _gameModePicker.Index = source.DefaultGameMode == GameMode.Creative ? 1 : 0;
        this.RefreshGameModePickerText();
        _allowCheatsCheckbox.IsChecked = source.AllowCheats;
        _allowCheatsCheckbox.IsFocused = false;
    }

    /// <summary>Opens Rename World mode for <paramref name="world"/> (tests &amp; UI).</summary>
    public void OpenEdit(LocalWorldEntry world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _mode = SingleplayerWorldScene.WorldScreenMode.Edit;
        _editingWorld = world;
        _formFieldFocus = NameFocus;
        _formConfirmButton.Text = GameText.Get("multiplayer.save");
        _nameField.Text = world.Name;
        _seedField.Text = string.Empty;
        _nameField.IsFocused = true;
        _gameModePicker.Index = world.DefaultGameMode == GameMode.Creative ? 1 : 0;
        _gameModePicker.IsEnabled = world.AllowCheats;
        this.RefreshGameModePickerText();
        _allowCheatsCheckbox.IsChecked = world.AllowCheats;
        _allowCheatsCheckbox.IsFocused = false;
    }

    /// <summary>Forgets the edited world once the scene is back on the list.</summary>
    public void Close()
    {
        _mode = SingleplayerWorldScene.WorldScreenMode.Create;
        _editingWorld = null;
    }

    /// <summary>Saves the edited world, or creates the new one; returns it and whether it is new.</summary>
    public (LocalWorldEntry World, bool Created) Submit(ILocalWorldStore worlds)
    {
        string rawName = _nameField.Text.Trim();
        string worldName = rawName.Length > 0 ? rawName : GameText.Get("singleplayer.default_name");
        if (this.IsEdit && _editingWorld is { } target)
        {
            GameMode nextMode = _allowCheatsCheckbox.IsChecked ? this.SelectedGameMode : target.DefaultGameMode;
            LocalWorldEntry updated = worlds.Update(target.Id, worldName, _allowCheatsCheckbox.IsChecked, nextMode);
            return (updated, false);
        }

        ulong seed = SingleplayerWorldScene.ResolveSeed(_seedField.Text);
        LocalWorldEntry created = worlds.Create(worldName, seed, _allowCheatsCheckbox.IsChecked, this.SelectedGameMode);
        return (created, true);
    }

    public RectangleF Layout(int width, float bandTop, float bandBottom)
    {
        const float formW = 520f;
        float fx = MathF.Floor((width - formW) * 0.5f);
        float fy = bandTop + 46f;
        _nameField.Bounds = new RectangleF(fx, fy, formW, 40f);
        if (_mode == SingleplayerWorldScene.WorldScreenMode.Create)
        {
            _seedField.Bounds = new RectangleF(fx, fy + 86f, formW, 40f);
            _gameModePicker.Bounds = new RectangleF(fx, fy + 140f, formW, 38f);
            _allowCheatsCheckbox.Bounds = new RectangleF(fx, fy + 190f, formW, 46f);
        }
        else
        {
            _seedField.Bounds = default;
            _gameModePicker.Bounds = new RectangleF(fx, fy + 58f, formW, 38f);
            _allowCheatsCheckbox.Bounds = new RectangleF(fx, fy + 108f, formW, 46f);
        }

        float halfW = MathF.Floor((formW - 14f) * 0.5f);
        float btnY = bandBottom + 24f;
        _formConfirmButton.Bounds = new RectangleF(fx, btnY, halfW, 40f);
        _formCancelButton.Bounds = new RectangleF(fx + halfW + 14f, btnY, formW - halfW - 14f, 40f);
        return new RectangleF(fx, bandTop, formW, _formConfirmButton.Bounds.Bottom - bandTop);
    }

    public FormAction Update(KeyboardSnapshot kb, Vector2 mousePos, bool leftDown, bool leftPressed, float dt, bool busy)
    {
        if (kb.IsKeyPressed(Key.Escape) && !busy)
        {
            return FormAction.Cancel;
        }

        if (!busy && kb.IsKeyPressed(Key.Tab))
        {
            this.MoveFocus(kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight) ? -1 : 1);
        }

        if (!busy && leftPressed)
        {
            if (_nameField.Bounds.Contains(mousePos))
            {
                _formFieldFocus = NameFocus;
            }
            else if (_mode == SingleplayerWorldScene.WorldScreenMode.Create && _seedField.Bounds.Contains(mousePos))
            {
                _formFieldFocus = SeedFocus;
            }
        }

        bool enter = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        bool activate = !busy && (enter || kb.IsKeyPressed(Key.Space));
        if (activate && _formFieldFocus == CheatsFocus)
        {
            _allowCheatsCheckbox.IsChecked = !_allowCheatsCheckbox.IsChecked;
        }

        _nameField.IsFocused = !busy && _formFieldFocus == NameFocus;
        _seedField.IsFocused = !busy && _mode == SingleplayerWorldScene.WorldScreenMode.Create && _formFieldFocus == SeedFocus;
        _gameModePicker.IsFocused = !busy && _formFieldFocus == ModeFocus;
        _allowCheatsCheckbox.IsFocused = !busy && _formFieldFocus == CheatsFocus;
        _formConfirmButton.IsFocused = _formFieldFocus == ConfirmFocus;
        _formCancelButton.IsFocused = _formFieldFocus == CancelFocus;
        _nameField.Update(dt, mousePos, leftPressed: false);
        if (_mode == SingleplayerWorldScene.WorldScreenMode.Create)
        {
            _seedField.Update(dt, mousePos, leftPressed: false);
        }

        _ = _allowCheatsCheckbox.Update(mousePos, !busy && leftPressed, dt);
        if (_mode == SingleplayerWorldScene.WorldScreenMode.Edit)
        {
            _gameModePicker.IsEnabled = _allowCheatsCheckbox.IsChecked;
            if (!_allowCheatsCheckbox.IsChecked && _editingWorld is { } editing)
            {
                _gameModePicker.Index = editing.DefaultGameMode == GameMode.Creative ? 1 : 0;
            }
        }
        else
        {
            _gameModePicker.IsEnabled = true;
        }

        _ = _gameModePicker.Update(mousePos, leftDown, !busy && leftPressed, dt);
        if (_gameModePicker.IsFocused)
        {
            int step = kb.IsKeyPressed(Key.Left) ? -1 : kb.IsKeyPressed(Key.Right) || activate ? 1 : 0;
            _ = _gameModePicker.Step(step);
        }

        this.RefreshGameModePickerText();

        _formConfirmButton.IsEnabled = !busy;
        _formConfirmButton.IsBusy = busy;
        _formCancelButton.IsEnabled = !busy;

        if (_formCancelButton.Update(mousePos, leftDown, leftPressed, dt) || (activate && _formFieldFocus == CancelFocus))
        {
            return FormAction.Cancel;
        }

        // Enter in a text field submits; on the mode and cheats rows it belongs to the row.
        bool submit = (!busy && enter && _formFieldFocus is NameFocus or SeedFocus) || (activate && _formFieldFocus == ConfirmFocus);
        return _formConfirmButton.Update(mousePos, leftDown, leftPressed, dt) || submit ? FormAction.Submit : FormAction.None;
    }

    private void MoveFocus(int step)
    {
        do
        {
            _formFieldFocus = (_formFieldFocus + step + FocusCount) % FocusCount;
        }
        while ((_formFieldFocus == SeedFocus && this.IsEdit) || (_formFieldFocus == ModeFocus && !_gameModePicker.IsEnabled));
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _nameField.DrawSkin(spriteBatch, skin);
        if (_mode == SingleplayerWorldScene.WorldScreenMode.Create)
        {
            _seedField.DrawSkin(spriteBatch, skin);
        }

        _gameModePicker.DrawSkin(spriteBatch, skin);
        _allowCheatsCheckbox.DrawSkin(spriteBatch, skin);
        _formConfirmButton.DrawSkin(spriteBatch, skin);
        _formCancelButton.DrawSkin(spriteBatch, skin);
    }

    public void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        _nameField.DrawCursorGeometry(geometry, font);
        if (_mode == SingleplayerWorldScene.WorldScreenMode.Create)
        {
            _seedField.DrawCursorGeometry(geometry, font);
        }

        _gameModePicker.DrawOverlay(geometry);
        _allowCheatsCheckbox.DrawGeometry(geometry);
        _formConfirmButton.DrawOverlay(geometry);
        _formCancelButton.DrawOverlay(geometry);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        _nameField.DrawText(spriteBatch, font);
        if (_mode == SingleplayerWorldScene.WorldScreenMode.Create)
        {
            _seedField.DrawText(spriteBatch, font);
        }

        _gameModePicker.DrawText(spriteBatch, font);
        _allowCheatsCheckbox.DrawText(spriteBatch, font);
        _formConfirmButton.DrawText(spriteBatch, font);
        _formCancelButton.DrawText(spriteBatch, font);
    }

    public void AppendChar(char ch)
    {
        _ = _nameField.AppendChar(ch);
        if (_mode == SingleplayerWorldScene.WorldScreenMode.Create)
        {
            _ = _seedField.AppendChar(ch);
        }
    }

    public void Backspace()
    {
        _nameField.Backspace();
        if (_mode == SingleplayerWorldScene.WorldScreenMode.Create)
        {
            _seedField.Backspace();
        }
    }

    private void RefreshGameModePickerText()
    {
        string modeLabel = GameText.Get(_gameModePicker.Index == 1 ? "gamemode.creative" : "gamemode.survival");
        _gameModePicker.Text = $"{GameText.Get("singleplayer.field.game_mode")}: {modeLabel}";
        _gameModePicker.IndexText = $"{_gameModePicker.Index + 1}/2";
    }
}
