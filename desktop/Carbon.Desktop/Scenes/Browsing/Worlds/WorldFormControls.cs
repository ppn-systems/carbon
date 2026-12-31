// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu.Browsing.Worlds;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Browsing.Worlds;

/// <summary>
/// The fields, the game mode picker and the cheats box of the world form, kept in step with the draft: where they are,
/// what they show and how they draw.
/// </summary>
internal sealed class WorldFormControls(WorldDraft draft)
{
    private readonly MenuTextField _name = new(
        GameText.Get("singleplayer.field.name"),
        GameText.Get("singleplayer.hint.name"),
        GameText.Get("singleplayer.default_name"),
        isPassword: false,
        maxLength: LocalWorldEntry.MaxNameLength);
    private readonly MenuTextField _seed = new(
        GameText.Get("singleplayer.field.seed"),
        GameText.Get("singleplayer.hint.seed"),
        string.Empty,
        isPassword: false,
        maxLength: 32);
    private readonly MenuPicker _mode = new(2);
    private readonly MenuCheckbox _cheats = new(GameText.Get("singleplayer.field.allow_cheats"))
    {
        Note = GameText.Get("singleplayer.hint.allow_cheats"),
    };

    private readonly MenuButton _dice = new(string.Empty);

    private GameMode _wordedMode;
    private int _wordedLanguage = -1;
    private bool _wordedCheatsOpen = true;

    public MenuTextField Name => _name;

    public MenuTextField Seed => _seed;

    /// <summary>Gets the button beside the seed that draws a new one.</summary>
    public MenuButton Dice => _dice;

    public MenuPicker Mode => _mode;

    public MenuCheckbox Cheats => _cheats;

    /// <summary>Fills the controls with what the draft starts with.</summary>
    public void Load()
    {
        _name.Text = draft.Name;
        _seed.Text = draft.Seed;
        _cheats.IsFocused = false;
        _seed.IsFocused = false;
        _name.IsFocused = true;
        this.Follow();
    }

    /// <summary>Shows the draft's choices; the picker's texts are built only when the mode or the language changed.</summary>
    public void Follow()
    {
        _cheats.IsChecked = draft.AllowCheats;
        _cheats.IsEnabled = draft.CanAllowCheats;
        _mode.IsEnabled = draft.CanChangeMode;
        _mode.Index = draft.Mode == GameMode.Creative ? 1 : 0;
        int language = GameText.Current.Version;
        if (_wordedLanguage == language && _wordedMode == draft.Mode && _wordedCheatsOpen == draft.CanAllowCheats)
        {
            return;
        }

        _wordedLanguage = language;
        _wordedCheatsOpen = draft.CanAllowCheats;
        _wordedMode = draft.Mode;
        _cheats.Note = GameText.Get(draft.CanAllowCheats ? "singleplayer.hint.allow_cheats" : "singleplayer.hint.one_life_cheats");
        string label = GameText.Get(_mode.Index == 1 ? "gamemode.creative" : "gamemode.survival");
        _mode.Text = $"{GameText.Get("singleplayer.field.game_mode")}: {label}";
        _mode.IndexText = $"{_mode.Index + 1}/2";
    }

    /// <summary>Takes the mode the picker was moved to.</summary>
    public void TakeMode() => draft.Mode = _mode.Index == 1 ? GameMode.Creative : GameMode.Survival;

    public void Layout(float x, float y, float width)
    {
        _name.Bounds = new RectangleF(x, y, width, 40f);
        if (!draft.IsEdit)
        {
            _seed.Bounds = new RectangleF(x, y + 86f, width - 50f, 40f);
            _dice.Bounds = new RectangleF(x + width - 40f, y + 86f, 40f, 40f);
            _mode.Bounds = new RectangleF(x, y + 140f, width, 38f);
            _cheats.Bounds = new RectangleF(x, y + 190f, width, 46f);
        }
        else
        {
            _seed.Bounds = default;
            _dice.Bounds = default;
            _mode.Bounds = new RectangleF(x, y + 58f, width, 38f);
            _cheats.Bounds = new RectangleF(x, y + 108f, width, 46f);
        }
    }

    /// <summary>Writes a newly drawn number into the seed field.</summary>
    public void RollSeed() => _seed.Text = WorldSeed.Draw();

    public void AppendChar(char ch)
    {
        _ = _name.AppendChar(ch);
        if (!draft.IsEdit)
        {
            _ = _seed.AppendChar(ch);
        }
    }

    public void Backspace()
    {
        _name.Backspace();
        if (!draft.IsEdit)
        {
            _seed.Backspace();
        }
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _name.DrawSkin(spriteBatch, skin);
        if (!draft.IsEdit)
        {
            _seed.DrawSkin(spriteBatch, skin);
        }

        _mode.DrawSkin(spriteBatch, skin);
        _cheats.DrawSkin(spriteBatch, skin);
    }

    public void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        _name.DrawCursorGeometry(geometry, font);
        if (!draft.IsEdit)
        {
            _seed.DrawCursorGeometry(geometry, font);
            RectangleF die = _dice.ContentBounds();
            MenuIcons.DrawDie(geometry, new Vector2(die.X + (die.Width * 0.5f), die.Y + (die.Height * 0.5f)), UiPalette.TextPrimary);
        }

        _mode.DrawOverlay(geometry);
        _cheats.DrawGeometry(geometry);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        _name.DrawText(spriteBatch, font);
        if (!draft.IsEdit)
        {
            _seed.DrawText(spriteBatch, font);
        }

        _mode.DrawText(spriteBatch, font);
        _cheats.DrawText(spriteBatch, font);
    }
}
