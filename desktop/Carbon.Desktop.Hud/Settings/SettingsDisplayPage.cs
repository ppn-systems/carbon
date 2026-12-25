// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Windows;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>The Options page: the display rows in two columns, and a singleplayer world's cheats and game mode.</summary>
internal sealed class SettingsDisplayPage : SettingsPageView
{
    private readonly SettingsDisplayRows _rows;
    private readonly SettingsWorldRows _world;

    private readonly DisplaySettings _display;
    private readonly Func<double> _clock;

    public SettingsDisplayPage(UiSettingsStore store, Func<double> clock)
    {
        _display = store.Settings.Display;
        _clock = clock;
        _rows = new SettingsDisplayRows(store, () => this.Context);
        _world = new SettingsWorldRows(() => this.Context);
    }

    /// <summary>Gets the rows, in grid order.</summary>
    public IReadOnlyList<SettingRow> Rows => _rows.All;

    /// <summary>Gets the camera zoom row.</summary>
    public SettingRow Zoom => _rows.Zoom;

    /// <summary>Gets the graphics quality row.</summary>
    public SettingRow Quality => _rows.Quality;

    /// <summary>Gets the UI scale row.</summary>
    public SettingRow UiScale => _rows.UiScale;

    /// <summary>Gets the pixel art row.</summary>
    public SettingRow PixelArt => _rows.PixelArt;

    public override SettingsPage Id => SettingsPage.Options;

    public override string HeadingKey => "settings.title";

    public override int FocusCount => _rows.All.Count + 1;

    public override RectangleF RowRect(int index, float ox, float oy) => GetDisplayOptionRect(ox, oy, index);

    public override void CollectStops(HudFocusTargets targets, float ox, float oy)
    {
        for (int i = 0; i < _rows.All.Count; i++)
        {
            targets.Add(GetDisplayOptionRect(ox, oy, i));
        }

        if (this.Context.IsSingleplayer)
        {
            targets.Add(GetLocalCheatsButtonRect(ox, oy));
            targets.Add(GetLocalGameModeButtonRect(ox, oy));
        }
    }

    public override SettingsModalAction Click(Vector2 point, float ox, float oy)
    {
        if (this.Context.IsSingleplayer && _world.TryClick(point, ox, oy, out SettingsModalAction world))
        {
            return world;
        }

        for (int i = 0; i < _rows.All.Count; i++)
        {
            if (GetDisplayOptionRect(ox, oy, i).Contains(point))
            {
                return _rows.All[i].Press();
            }
        }

        return SettingsModalAction.None;
    }

    public override void DrawSkin(in SettingsSkinPass pass, float ox, float oy)
    {
        for (int i = 0; i < _rows.All.Count; i++)
        {
            SettingsOptionRow.DrawSkin(in pass, GetDisplayOptionRect(ox, oy, i), _rows.All[i]);
        }

        if (this.Context.IsSingleplayer)
        {
            _world.DrawSkin(in pass, ox, oy);
        }
    }

    public override void DrawText(SpriteBatch spriteBatch, BitmapFont font, float ox, float oy)
    {
        ColorRgba outline = UiPalette.TextOutline;
        for (int i = 0; i < _rows.All.Count; i++)
        {
            SettingRow row = _rows.All[i];
            RectangleF rect = GetDisplayOptionRect(ox, oy, i);
            SettingsOptionRow.DrawText(spriteBatch, font, in rect, GameText.Get(row.LabelKey), row.Value, outline);
        }

        if (this.Context.IsSingleplayer)
        {
            _world.DrawText(spriteBatch, font, ox, oy);
        }
    }

    /// <summary>Gets whether the question before cheats are first allowed is open.</summary>
    public bool IsConfirmingCheats => _world.Dialog.IsOpen;

    public override bool IsAsking => this.Context.IsSingleplayer && _world.Dialog.IsOpen;

    public override SettingsModalAction AnswerQuestion(Vector2 point, int viewportWidth, int viewportHeight) =>
        _world.Dialog.HandleClick(point, viewportWidth, viewportHeight);

    public override bool DismissQuestion()
    {
        bool asked = _world.Dialog.IsOpen;
        _world.Dialog.Dismiss();
        return asked;
    }

    public override void DrawQuestion(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int viewportWidth, int viewportHeight, Vector2? mouse)
    {
        if (this.Context.IsSingleplayer)
        {
            _world.Dialog.Draw(spriteBatch, skin, font, viewportWidth, viewportHeight, mouse, _clock(), _display.ReduceMotion);
        }
    }

    public override void Leave() => _world.Dialog.Dismiss();
}
