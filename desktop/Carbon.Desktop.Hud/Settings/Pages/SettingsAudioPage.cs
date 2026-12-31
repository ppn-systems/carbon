// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings.Pages;

/// <summary>
/// The Music &amp; Sounds page: volume sliders, switches and the output device. A held slider follows the pointer and is
/// written once, when the hold ends.
/// </summary>
internal sealed class SettingsAudioPage : SettingsPageView
{
    internal const int SliderCount = 5;
    private const float SliderPadX = 14f;

    private readonly UiSettingsStore _store;
    private readonly SettingRow[] _rows;
    private int _held = -1;
    private bool _unsaved;

    public SettingsAudioPage(UiSettingsStore store)
    {
        _store = store;
        _rows = SettingsAudioRows.Create(store, () => this.Devices);
    }

    /// <summary>Gets or sets the output devices offered (empty = system default only).</summary>
    public IReadOnlyList<string> Devices { get; set; } = [];

    /// <summary>Gets whether a slider is held.</summary>
    public bool IsHolding => _held >= 0;

    public override SettingsPage Id => SettingsPage.Audio;

    public override string HeadingKey => "settings.audio_title";

    public override int FocusCount => _rows.Length + 1;

    public override RectangleF RowRect(int index, float ox, float oy) => GetOptionButtonRect(ox, oy, index / 2, index % 2);

    public override bool IsSliderStop(int index) => index is >= 0 and < SliderCount;

    public override void CollectStops(HudFocusTargets targets, float ox, float oy)
    {
        for (int i = 0; i < _rows.Length; i++)
        {
            if (this.IsSliderStop(i))
            {
                targets.AddSlider(this.RowRect(i, ox, oy), this, i);
            }
            else
            {
                targets.Add(this.RowRect(i, ox, oy));
            }
        }
    }

    public override SettingsModalAction Click(Vector2 point, float ox, float oy)
    {
        for (int i = 0; i < _rows.Length; i++)
        {
            RectangleF rect = this.RowRect(i, ox, oy);
            if (!rect.Contains(point))
            {
                continue;
            }

            if (_rows[i].Kind != SettingRowKind.Volume)
            {
                return _rows[i].Press();
            }

            _held = i;
            this.Drag(point, ox, oy);
            return SettingsModalAction.SettingChanged;
        }

        return SettingsModalAction.None;
    }

    /// <summary>
    /// Follows the pointer with a held slider, heard at once, and ends the hold when the button is no longer down. It costs
    /// nothing while no slider is held.
    /// </summary>
    public void Hold(Vector2 point, bool down, int viewportWidth, int viewportHeight)
    {
        if (!down)
        {
            this.Release();
        }
        else if (this.IsHolding)
        {
            RectangleF panel = this.Panel(viewportWidth, viewportHeight);
            this.Drag(point, panel.X, panel.Y);
        }
    }

    /// <summary>Ends the hold and writes what it changed.</summary>
    public void Release()
    {
        _held = -1;
        if (_unsaved)
        {
            _unsaved = false;
            _store.Take(_store.Settings.Audio);
        }
    }

    public override bool TakeKey(int slider, EditingKey key)
    {
        int notches = key == EditingKey.Left ? -1 : key == EditingKey.Right ? 1 : 0;
        if (notches == 0 || !this.IsSliderStop(slider) || !_rows[slider].SetLevel(_rows[slider].Level + (notches * AudioSettings.VolumeStep)))
        {
            return false;
        }

        _store.Take(_store.Settings.Audio);
        return true;
    }

    public override void Leave() => this.Release();

    // Heard at once, written by Release.
    private void Drag(Vector2 point, float ox, float oy)
    {
        if (_held < 0 || !_rows[_held].SetLevel(SliderValueAt(this.RowRect(_held, ox, oy), point.X)))
        {
            return;
        }

        _unsaved = true;
        _store.Tell(_store.Settings.Audio);
    }

    public override void DrawSkin(in SettingsSkinPass pass, float ox, float oy)
    {
        for (int i = 0; i < _rows.Length; i++)
        {
            RectangleF rect = this.RowRect(i, ox, oy);
            SettingsOptionRow.DrawSkin(in pass, rect, _rows[i]);
            if (_rows[i].Kind == SettingRowKind.Volume)
            {
                RectangleF track = new(rect.X + SliderPadX, rect.Bottom - 8f, rect.Width - (2f * SliderPadX), UiGauge.Thin);
                UiGauge.Draw(pass.SpriteBatch, pass.Skin, in track, _rows[i].Level / (float)AudioSettings.MaxVolume, UiPalette.Ember);
            }
        }
    }

    public override void DrawText(SpriteBatch spriteBatch, BitmapFont font, float ox, float oy)
    {
        for (int i = 0; i < _rows.Length; i++)
        {
            SettingRow row = _rows[i];
            RectangleF rect = this.RowRect(i, ox, oy);
            bool slider = row.Kind == SettingRowKind.Volume;
            SettingsOptionRow.DrawText(
                spriteBatch,
                font,
                in rect,
                GameText.Get(row.LabelKey),
                slider ? SettingsOptionLabels.PercentText[row.Level] : row.Value,
                UiPalette.TextOutline,
                lift: slider ? 4f : 0f);
        }
    }

    internal static int SliderValueAt(in RectangleF row, float mouseX)
    {
        const int notches = AudioSettings.MaxVolume / AudioSettings.VolumeStep;
        float t = (mouseX - (row.X + SliderPadX)) / MathF.Max(1f, row.Width - (2f * SliderPadX));
        return (int)MathF.Round(Math.Clamp(t, 0f, 1f) * notches) * AudioSettings.VolumeStep;
    }
}
