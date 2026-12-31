// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Graphics.Windowing.Configuration;

namespace Carbon.Desktop.Hud.Settings.Pages;

/// <summary>The rows about the window, the screen, the language and pausing a world of one's own. Each change is taken by the store once.</summary>
internal sealed class SettingsDisplayRows
{
    private readonly UiSettingsStore _store;
    private readonly Func<SettingsModalContext> _context;

    public SettingsDisplayRows(UiSettingsStore store, Func<SettingsModalContext> context)
    {
        _store = store;
        _context = context;
        DisplaySettings display = store.Settings.Display;
        this.Zoom = SettingRow.Choice(
            "settings.camera_zoom",
            () => GameText.Get(SettingsOptionLabels.ZoomLabelKey(display.CameraZoomPreset)),
            () => this.Change(display.CycleCameraZoom),
            SettingsModalAction.ZoomChanged);
        this.Quality = SettingRow.Choice(
            "settings.graphics_quality",
            () => GameText.Get(SettingsOptionLabels.GraphicsQualityLabelKey(display.GraphicsQuality)),
            () => this.Change(display.CycleGraphicsQuality));
        this.UiScale = SettingRow.Choice(
            "settings.ui_scale",
            () => GameText.Get(SettingsOptionLabels.UiScaleLabelKey(display.UiScaleChoice)),
            () => this.Change(display.CycleUiScale));
        this.PixelArt = this.Switch("settings.pixel_art", () => display.PixelArtMode, () => display.PixelArtMode = !display.PixelArtMode);

        // In grid order, two to a line.
        this.All =
        [
            this.Switch("settings.show_minimap", () => display.ShowMinimap, () => display.ShowMinimap = !display.ShowMinimap),
            this.Switch(
                "settings.show_combat_numbers", () => display.ShowCombatNumbers, () => display.ShowCombatNumbers = !display.ShowCombatNumbers),
            this.Switch("combat_feel.screen_shake", () => display.ScreenShake, () => display.ScreenShake = !display.ScreenShake),
            this.Switch("combat_feel.reduce_flashes", () => display.ReduceFlashes, () => display.ReduceFlashes = !display.ReduceFlashes),
            this.Switch("combat_feel.reduce_motion", () => display.ReduceMotion, () => display.ReduceMotion = !display.ReduceMotion),
            this.Zoom,
            this.Quality,
            this.UiScale,
            SettingRow.Choice("settings.language", static () => GameText.Current.Locale.NativeName, () => TakeNextLanguage(_store)),
            this.PixelArt,
            SettingRow.Choice(
                "settings.pixel_scale",
                () => SettingsOptionLabels.PixelScaleText(display.PixelScaleChoice),
                () => this.Change(display.CyclePixelScale)),
            this.Switch("settings.show_realm_titles", () => display.ShowRealmTitles, () => display.ShowRealmTitles = !display.ShowRealmTitles),
            .. this.WindowRows(),
            this.Switch("settings.show_ping", () => display.ShowPing, () => display.ShowPing = !display.ShowPing),
            this.Switch("settings.show_debug", () => display.ShowDebug, () => display.ShowDebug = !display.ShowDebug),
            SettingRow.Choice(
                "settings.log_folder", static () => GameText.Get("settings.open_log_folder"), () => _context().OpenLogFolder?.Invoke()),
            this.PauseWhenAwaySwitch(),
        ];
    }

    public IReadOnlyList<SettingRow> All { get; }

    public SettingRow Zoom { get; }

    public SettingRow Quality { get; }

    public SettingRow UiScale { get; }

    public SettingRow PixelArt { get; }

    /// <summary>Takes the language after the one shown.</summary>
    internal static void TakeNextLanguage(UiSettingsStore store) => _ = LanguagePreference.Take(store, NextLocaleCode(GameText.Current));

    // The window keeps and saves these itself (WindowPreferenceFile): no group of the settings holds them.
    private SettingRow[] WindowRows() =>
    [
        SettingRow.Choice(
            "settings.window_mode",
            () => GameText.Get(SettingsOptionLabels.WindowModeLabelKey(_context().Window?.DisplayMode ?? WindowDisplayMode.Windowed)),
            () => _context().Window?.SetDisplayMode((WindowDisplayMode)(((int)_context().Window!.DisplayMode + 1) % 3))),
        SettingRow.Switch(
            "settings.vsync",
            () => _context().Window?.IsVSyncEnabled ?? true,
            () =>
            {
                if (_context().Window is { } window)
                {
                    window.IsVSyncEnabled = !window.IsVSyncEnabled;
                }
            }),
        SettingRow.Choice(
            "settings.frame_cap",
            () => SettingsOptionLabels.FrameCapText(_context().Window?.FrameCap ?? 0),
            () =>
            {
                if (_context().Window is { } window)
                {
                    window.FrameCap = WindowPreferences.NextFrameCap(window.FrameCap);
                }
            }),
    ];

    // Only a singleplayer world pauses (ADR-199); the title screen offers it too, as it does every other preference.
    private SettingRow PauseWhenAwaySwitch()
    {
        GeneralSettings general = _store.Settings.General;
        return SettingRow.Switch("settings.pause_when_away", () => general.PauseWhenAway, () =>
        {
            general.PauseWhenAway = !general.PauseWhenAway;
            _store.Take(general);
        });
    }

    private SettingRow Switch(string labelKey, Func<bool> isOn, Action toggle) => SettingRow.Switch(labelKey, isOn, () => this.Change(toggle));

    private void Change(Action change)
    {
        change();
        _store.Take(_store.Settings.Display);
    }

    private static string NextLocaleCode(ILocalizer localizer)
    {
        IReadOnlyList<LocaleInfo> locales = localizer.Locales;
        for (int i = 0; i < locales.Count; i++)
        {
            if (string.Equals(locales[i].Code, localizer.Language, StringComparison.Ordinal))
            {
                return locales[(i + 1) % locales.Count].Code;
            }
        }

        return locales.Count > 0 ? locales[0].Code : localizer.Language;
    }
}
