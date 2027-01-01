// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing.Worlds;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Scenes.Browsing.Worlds;

/// <summary>The page of a world's rules (ADR-202 D6), reached from the row of the world form and left back to it.</summary>
internal sealed class WorldRulesPage : IMenuPage
{
    private readonly UiScaleState _ui;
    private readonly WorldRulesControls _controls;
    private readonly MenuButton _done = new(GameText.Get("rules.done"), MenuButtonStyle.Primary);
    private readonly MenuButtonRing<WorldRulesStop> _ring;

    public WorldRulesPage(MenuStage stage, WorldDraft draft)
    {
        ArgumentNullException.ThrowIfNull(stage);
        _ui = stage.Ui;
        _controls = new WorldRulesControls(draft);
        MenuStop<WorldRulesStop>[] stops = new MenuStop<WorldRulesStop>[_controls.Count + 1];
        for (int i = 0; i < _controls.Count; i++)
        {
            MenuPicker picker = _controls[(WorldRule)i];
            stops[i] = new((WorldRulesStop)i, Show: focused => picker.IsFocused = focused);
        }

        stops[^1] = new(WorldRulesStop.Done, _done);
        _ring = new MenuButtonRing<WorldRulesStop>(stage.Audio, stops);
    }

    public string Title => GameText.Get("rules.title");

    public float BandTop => 76f;

    /// <inheritdoc/>
    public float BandInset => PagedMenuScene.PageBandInset;

    /// <summary>Gets the focused stop.</summary>
    internal WorldRulesStop Focus => _ring.Current;

    internal WorldRulesControls Controls => _controls;

    internal RectangleF DoneButtonBounds => _done.Bounds;

    /// <summary>Shows the draft's rules, with the first one focused.</summary>
    public void Load()
    {
        _ring.Current = WorldRulesStop.Difficulty;
        _done.Text = GameText.Get("rules.done");
        _controls.Follow();
    }

    public RectangleF Layout(int width, float bandTop, float bandBottom)
    {
        const float formW = 560f;
        float fx = MathF.Floor((width - formW) * 0.5f);
        _controls.Layout(fx, bandTop + 24f, formW);
        _done.Bounds = new RectangleF(MathF.Floor((width - 260f) * 0.5f), bandBottom + 24f, 260f, 40f);
        return new RectangleF(fx, bandTop, formW, _done.Bounds.Bottom - bandTop);
    }

    public MenuStep Update(in MenuFrame frame)
    {
        if (frame.Keys.IsKeyPressed(Key.Escape))
        {
            return MenuStep.FormAgain;
        }

        if (frame.Keys.IsKeyPressed(Key.Tab))
        {
            _ring.Move(reverse: frame.Shift);
        }
        else if (frame.Keys.IsKeyPressed(Key.Down) || frame.Keys.IsKeyPressed(Key.Up))
        {
            _ring.Move(reverse: frame.Keys.IsKeyPressed(Key.Up));
        }

        _ring.Show();
        bool activate = frame.Activate;
        int step = frame.Keys.IsKeyPressed(Key.Left) ? -1 : frame.Keys.IsKeyPressed(Key.Right) || activate ? 1 : 0;
        _controls.Update(in frame, step);
        return _ring.Update(in frame, activate) == WorldRulesStop.Done ? MenuStep.FormAgain : default;
    }

    public void AppendChar(char ch)
    {
    }

    public void Backspace()
    {
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _controls.DrawSkins(spriteBatch, skin);
        _ring.DrawSkins(spriteBatch, skin);
    }

    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, in MenuCanvas canvas)
    {
        _controls.DrawGeometry(geometry);
        _ring.DrawOverlays(geometry);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas)
    {
        _controls.DrawTexts(spriteBatch, font, _ui.FontSet?.Caption ?? font);
        _ring.DrawTexts(spriteBatch, font);
    }
}
