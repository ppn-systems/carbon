// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Menu.Browsing.Worlds;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Economy.Rules;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Scenes.Browsing.Worlds;

/// <summary>The Create New World and Edit World page of the world screen.</summary>
internal sealed class WorldFormPage : IMenuPage
{
    private readonly LocalWorldList _worlds;
    private readonly WorldDraft _draft;
    private readonly WorldListPage _list;
    private readonly Action<MenuStatus> _status;
    private readonly WorldFormControls _controls;
    private readonly LandPicturePanel _land;
    private readonly MenuButton _confirm = new(GameText.Get("singleplayer.create_play"), MenuButtonStyle.Primary);
    private readonly MenuButton _cancel = new(GameText.Get("singleplayer.cancel"), MenuButtonStyle.Secondary);
    private readonly MenuButtonRing<WorldFormStop> _ring;
    private readonly MenuButton _rules = new(string.Empty);
    private string _summary = string.Empty;
    private RectangleF _summaryBox;
    private WorldRules? _wordedRules;
    private int _wordedLanguage = -1;

    public WorldFormPage(
        MenuStage stage, LocalWorldList worlds, WorldDraft draft, WorldListPage list, LandPicturePanel land, Action<MenuStatus> status)
    {
        ArgumentNullException.ThrowIfNull(stage);
        _worlds = worlds;
        _draft = draft;
        _list = list;
        _land = land;
        _status = status;
        _controls = new WorldFormControls(draft);
        _ring = new MenuButtonRing<WorldFormStop>(
            stage.Audio,
            new(WorldFormStop.Name, Show: focused => _controls.Name.IsFocused = focused),
            new(WorldFormStop.Seed, Show: focused => _controls.Seed.IsFocused = focused && !_draft.IsEdit, Available: () => !_draft.IsEdit),
            new(WorldFormStop.Dice, _controls.Dice, Available: () => !_draft.IsEdit),
            new(WorldFormStop.Mode, Show: focused => _controls.Mode.IsFocused = focused, Available: () => _draft.CanChangeMode),
            new(WorldFormStop.Cheats, Show: focused => _controls.Cheats.IsFocused = focused),
            new(WorldFormStop.Rules, _rules),
            new(WorldFormStop.Confirm, _confirm),
            new(WorldFormStop.Cancel, _cancel));
    }

    public string Title => GameText.Get(_draft.IsEdit ? "singleplayer.header.edit" : "singleplayer.header.create");

    public float BandTop => 76f;

    /// <inheritdoc/>
    public float BandInset => PagedMenuScene.PageBandInset;

    /// <summary>Gets the focused stop.</summary>
    internal WorldFormStop Focus => _ring.Current;

    internal WorldDraft Draft => _draft;

    internal WorldFormControls Controls => _controls;

    internal RectangleF RulesButtonBounds => _rules.Bounds;

    internal LandPicturePanel Land => _land;

    /// <summary>Fills the form with what the draft starts with.</summary>
    public void Load()
    {
        _ring.Current = WorldFormStop.Name;
        _confirm.Text = GameText.Get(_draft.IsEdit ? "multiplayer.save" : "singleplayer.create_play");
        _controls.Load();
        this.WordRules();
        _land.Close();
    }

    public RectangleF Layout(int width, float bandTop, float bandBottom)
    {
        const float formW = 520f;
        float fx = _land.Layout(formW, width, bandTop + 46f, bandBottom);
        _controls.Layout(fx, bandTop + 46f, formW);
        _rules.Bounds = new RectangleF(fx, _controls.Cheats.Bounds.Bottom + 24f, formW, 40f);
        _summaryBox = new RectangleF(fx, _rules.Bounds.Bottom + 6f, formW, 20f);
        float halfW = MathF.Floor((formW - 14f) * 0.5f);
        float btnY = bandBottom + 24f;
        _confirm.Bounds = new RectangleF(fx, btnY, halfW, 40f);
        _cancel.Bounds = new RectangleF(fx + halfW + 14f, btnY, formW - halfW - 14f, 40f);
        return new RectangleF(fx, bandTop, formW, _confirm.Bounds.Bottom - bandTop);
    }

    public MenuStep Update(in MenuFrame frame)
    {
        if (frame.Keys.IsKeyPressed(Key.Escape))
        {
            return this.Cancel();
        }

        if (frame.Keys.IsKeyPressed(Key.Tab))
        {
            _ring.Move(reverse: frame.Shift);
        }

        if (frame.LeftPressed)
        {
            if (_controls.Name.Bounds.Contains(frame.Pointer))
            {
                _ring.Current = WorldFormStop.Name;
            }
            else if (!_draft.IsEdit && _controls.Seed.Bounds.Contains(frame.Pointer))
            {
                _ring.Current = WorldFormStop.Seed;
            }
        }

        bool activate = frame.Activate;
        if (activate && _ring.Is(WorldFormStop.Cheats))
        {
            _draft.AllowCheats = !_draft.AllowCheats;
        }

        _ring.Show();
        this.UpdateControls(in frame, activate);
        this.WordRules();

        // Enter in a text field submits; on the mode and cheats rows it belongs to the row.
        WorldFormStop? pressed = _ring.Update(in frame, activate);
        if (pressed == WorldFormStop.Cancel)
        {
            return this.Cancel();
        }

        if (pressed == WorldFormStop.Rules)
        {
            return MenuStep.Detail;
        }

        if (pressed == WorldFormStop.Dice)
        {
            _controls.RollSeed();
        }

        _land.Update(_controls.Seed.Text, frame.Dt);
        bool submit = frame.Enter && _ring.Current is WorldFormStop.Name or WorldFormStop.Seed;
        return pressed == WorldFormStop.Confirm || submit ? this.Submit() : default;
    }

    public void AppendChar(char ch) => _controls.AppendChar(ch);

    public void Backspace() => _controls.Backspace();

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _land.DrawSkins(spriteBatch, skin);
        _controls.DrawSkins(spriteBatch, skin);
        _ring.DrawSkins(spriteBatch, skin);
    }

    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, in MenuCanvas canvas)
    {
        _land.DrawGeometry(geometry);
        _controls.DrawGeometry(geometry, font);
        _ring.DrawOverlays(geometry);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas)
    {
        _land.DrawTexts(spriteBatch, font);
        _controls.DrawTexts(spriteBatch, font);
        _ring.DrawTexts(spriteBatch, font);
        UiText.DrawCenteredText(spriteBatch, font, _summary, in _summaryBox, UiPalette.TextMuted, UiPalette.TextOutline, 1f);
    }

    private void UpdateControls(in MenuFrame frame, bool activate)
    {
        _controls.Name.Update(frame.Dt, frame.Pointer, leftPressed: false);
        if (!_draft.IsEdit)
        {
            _controls.Seed.Update(frame.Dt, frame.Pointer, leftPressed: false);
        }

        _controls.Cheats.IsChecked = _draft.AllowCheats;
        if (_controls.Cheats.Update(frame.Pointer, frame.LeftPressed, frame.Dt))
        {
            _draft.AllowCheats = _controls.Cheats.IsChecked;
        }

        _controls.Follow();
        _ = _controls.Mode.Update(frame.Pointer, frame.LeftDown, frame.LeftPressed, frame.Dt);
        if (_controls.Mode.IsFocused)
        {
            int step = frame.Keys.IsKeyPressed(Key.Left) ? -1 : frame.Keys.IsKeyPressed(Key.Right) || activate ? 1 : 0;
            _ = _controls.Mode.Step(step);
        }

        _controls.TakeMode();
        _controls.Follow();
    }

    // The words under the row are built again only when the rules or the language changed.
    private void WordRules()
    {
        int language = GameText.Current.Version;
        if (_wordedLanguage != language || !ReferenceEquals(_wordedRules, _draft.Rules))
        {
            _wordedLanguage = language;
            _wordedRules = _draft.Rules;
            _rules.Text = GameText.Get("rules.title");
            _summary = WorldRuleWords.Summary(_draft.Rules);
        }
    }

    private MenuStep Submit()
    {
        (WorldSubmit result, MenuStatus status, LocalWorldEntry? world) = _worlds.Submit(_draft, _controls.Name.Text, _controls.Seed.Text);
        _status(status);
        // A refused form stays, so nothing typed is lost; a new world is opened at once.
        return result switch
        {
            WorldSubmit.Created => this.Leave(_list.OpenCreated(world!)),
            WorldSubmit.Saved => this.Leave(MenuStep.List),
            WorldSubmit.Refused => default,
            _ => default,
        };
    }

    private MenuStep Leave(MenuStep step)
    {
        _land.Close();
        return step;
    }

    private MenuStep Cancel()
    {
        _list.Return();
        _status(MenuStatus.None);
        return this.Leave(MenuStep.List);
    }
}
