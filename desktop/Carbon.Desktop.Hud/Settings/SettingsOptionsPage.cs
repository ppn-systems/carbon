// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Configuration;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Options tab page of <see cref="SettingsModalWidget"/>: 2-column display/gameplay tiles and singleplayer Allow Cheats.
/// </summary>
internal static class SettingsOptionsPage
{
    internal const int OptionCount = 15;

    internal static SettingsModalAction HandleClick(
        Vector2 mousePos,
        UiSettings settings,
        float ox,
        float oy,
        SettingsModalContext context,
        LocalCheatsConfirmDialog cheatsConfirmDialog)
    {
        if (context.IsSingleplayer && GetLocalCheatsButtonRect(ox, oy).Contains(mousePos))
        {
            if (!context.LocalCheatsEnabled && !context.LocalCheatsUsed)
            {
                cheatsConfirmDialog.Open();
                return SettingsModalAction.SettingChanged;
            }

            return SettingsModalAction.ToggleLocalCheats;
        }

        if (context.IsSingleplayer && GetLocalGameModeButtonRect(ox, oy).Contains(mousePos))
        {
            return context.LocalCheatsEnabled
                ? SettingsModalAction.ToggleLocalGameMode
                : SettingsModalAction.LockedGameModeAttempt;
        }

        for (int idx = 0; idx < OptionCount; idx++)
        {
            if (!GetDisplayOptionRect(ox, oy, idx).Contains(mousePos))
            {
                continue;
            }

            switch ((SettingsOptionId)idx)
            {
                case SettingsOptionId.WindowMode:
                    context.Window?.SetDisplayMode((WindowDisplayMode)(((int)context.Window.DisplayMode + 1) % 3));
                    return SettingsModalAction.SettingChanged;
                case SettingsOptionId.VSync:
                    if (context.Window is { } vsyncWindow)
                    {
                        vsyncWindow.IsVSyncEnabled = !vsyncWindow.IsVSyncEnabled;
                    }

                    return SettingsModalAction.SettingChanged;
                case SettingsOptionId.FrameCap:
                    if (context.Window is { } capWindow)
                    {
                        capWindow.FrameCap = WindowPreferences.NextFrameCap(capWindow.FrameCap);
                    }

                    return SettingsModalAction.SettingChanged;
                case SettingsOptionId.Minimap:
                    settings.ShowMinimap = !settings.ShowMinimap;
                    break;
                case SettingsOptionId.CombatNumbers:
                    settings.ShowCombatNumbers = !settings.ShowCombatNumbers;
                    break;
                case SettingsOptionId.ScreenShake:
                    settings.ScreenShake = !settings.ScreenShake;
                    break;
                case SettingsOptionId.ReduceFlashes:
                    settings.ReduceFlashes = !settings.ReduceFlashes;
                    break;
                case SettingsOptionId.ReduceMotion:
                    settings.ReduceMotion = !settings.ReduceMotion;
                    break;
                case SettingsOptionId.CameraZoom:
                    settings.CycleCameraZoom();
                    settings.Save();
                    return SettingsModalAction.ZoomChanged;
                case SettingsOptionId.GraphicsQuality:
                    settings.CycleGraphicsQuality();
                    break;
                case SettingsOptionId.UiScale:
                    settings.CycleUiScale();
                    break;
                case SettingsOptionId.PixelArt:
                    settings.TogglePixelArt();
                    break;
                case SettingsOptionId.PixelScale:
                    settings.CyclePixelScale();
                    break;
                case SettingsOptionId.RealmTitles:
                    settings.ShowRealmTitles = !settings.ShowRealmTitles;
                    break;
                case SettingsOptionId.Language:
                default:
                    CycleLanguage(settings);
                    break;
            }

            settings.Save();
            return SettingsModalAction.SettingChanged;
        }

        return SettingsModalAction.None;
    }

    internal static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        UiSettings settings,
        float ox,
        float oy,
        Vector2? mouseScreenPos,
        SettingsModalContext context)
    {
        for (int idx = 0; idx < OptionCount; idx++)
        {
            RectangleF rect = GetDisplayOptionRect(ox, oy, idx);
            bool hover = mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value);
            if (TryGetToggleState((SettingsOptionId)idx, settings, context, out bool on))
            {
                SettingsOptionLabels.DrawToggleButton(spriteBatch, skin, in rect, on, hover);
            }
            else
            {
                skin.DrawButton(
                    spriteBatch,
                    in rect,
                    hover ? UiPalette.SlotHoverFill : UiPalette.CardFill,
                    hover ? UiPalette.BorderActive : UiPalette.BorderOuter);
            }
        }

        if (context.IsSingleplayer)
        {
            RectangleF cheatsRect = GetLocalCheatsButtonRect(ox, oy);
            bool cheatsHover = mouseScreenPos.HasValue && cheatsRect.Contains(mouseScreenPos.Value);
            SettingsOptionLabels.DrawToggleButton(spriteBatch, skin, in cheatsRect, context.LocalCheatsEnabled, cheatsHover);

            RectangleF gmRect = GetLocalGameModeButtonRect(ox, oy);
            bool gmHover = context.LocalCheatsEnabled && mouseScreenPos.HasValue && gmRect.Contains(mouseScreenPos.Value);
            bool isCreative = context.ActiveGameMode == Carbon.Contracts.Common.GameMode.Creative;
            if (context.LocalCheatsEnabled)
            {
                SettingsOptionLabels.DrawToggleButton(spriteBatch, skin, in gmRect, isCreative, gmHover);
            }
            else
            {
                skin.DrawButton(spriteBatch, in gmRect, UiPalette.SlotFill, UiPalette.BorderSubtle);
            }
        }
    }

    internal static void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        UiSettings settings,
        float ox,
        float oy,
        SettingsModalContext context,
        ColorRgba outline)
    {
        for (int idx = 0; idx < OptionCount; idx++)
        {
            RectangleF rect = GetDisplayOptionRect(ox, oy, idx);
            SettingsOptionId option = (SettingsOptionId)idx;
            (string labelKey, string valueText) = ResolveOptionParts(option, settings, context);
            string labelText = GameText.Get(labelKey);
            bool isToggle = TryGetToggleState(option, settings, context, out bool toggleOn);
            SettingsOptionLabels.DrawOptionTileText(spriteBatch, font, in rect, labelText, valueText, isToggle, toggleOn, outline);
        }

        if (context.IsSingleplayer)
        {
            RectangleF cheatsRect = GetLocalCheatsButtonRect(ox, oy);
            string labelText = GameText.Get("singleplayer.field.allow_cheats");
            string valueText = SettingsOptionLabels.ToggleOnOffText(context.LocalCheatsEnabled);
            SettingsOptionLabels.DrawOptionTileText(spriteBatch, font, in cheatsRect, labelText, valueText, isToggle: true, context.LocalCheatsEnabled, outline);

            RectangleF gmRect = GetLocalGameModeButtonRect(ox, oy);
            bool isCreative = context.ActiveGameMode == Carbon.Contracts.Common.GameMode.Creative;
            string gmLabel = GameText.Get("settings.game_mode");
            string gmValue = GameText.Get(isCreative ? "gamemode.creative" : "gamemode.survival");
            SettingsOptionLabels.DrawOptionTileText(spriteBatch, font, in gmRect, gmLabel, gmValue, isToggle: context.LocalCheatsEnabled, isCreative, outline);
        }
    }

    internal static void CycleLanguage(UiSettings settings)
    {
        ILocalizer localizer = GameText.Current;
        if (localizer.SetLanguage(NextLocaleCode(localizer)))
        {
            settings.Language = localizer.Language;
        }
    }

    private static bool TryGetToggleState(SettingsOptionId option, UiSettings settings, in SettingsModalContext context, out bool on)
    {
        switch (option)
        {
            case SettingsOptionId.Minimap:
                on = settings.ShowMinimap;
                return true;
            case SettingsOptionId.CombatNumbers:
                on = settings.ShowCombatNumbers;
                return true;
            case SettingsOptionId.ScreenShake:
                on = settings.ScreenShake;
                return true;
            case SettingsOptionId.ReduceFlashes:
                on = settings.ReduceFlashes;
                return true;
            case SettingsOptionId.ReduceMotion:
                on = settings.ReduceMotion;
                return true;
            case SettingsOptionId.PixelArt:
                on = settings.PixelArtMode;
                return true;
            case SettingsOptionId.RealmTitles:
                on = settings.ShowRealmTitles;
                return true;
            case SettingsOptionId.VSync:
                on = context.Window?.IsVSyncEnabled ?? true;
                return true;
            case SettingsOptionId.WindowMode:
            case SettingsOptionId.FrameCap:
            case SettingsOptionId.CameraZoom:
            case SettingsOptionId.GraphicsQuality:
            case SettingsOptionId.UiScale:
            case SettingsOptionId.Language:
            case SettingsOptionId.PixelScale:
            default:
                on = false;
                return false;
        }
    }

    private static (string LabelKey, string ValueText) ResolveOptionParts(
        SettingsOptionId option, UiSettings settings, in SettingsModalContext context) => option switch
        {
            SettingsOptionId.WindowMode => ("settings.window_mode", GameText.Get(SettingsOptionLabels.WindowModeLabelKey(context.Window?.DisplayMode ?? WindowDisplayMode.Windowed))),
            SettingsOptionId.VSync => ("settings.vsync", SettingsOptionLabels.ToggleOnOffText(context.Window?.IsVSyncEnabled ?? true)),
            SettingsOptionId.FrameCap => ("settings.frame_cap", SettingsOptionLabels.FrameCapText(context.Window?.FrameCap ?? 0)),
            SettingsOptionId.Minimap => ("settings.show_minimap", SettingsOptionLabels.ToggleOnOffText(settings.ShowMinimap)),
            SettingsOptionId.CombatNumbers => ("settings.show_combat_numbers", SettingsOptionLabels.ToggleOnOffText(settings.ShowCombatNumbers)),
            SettingsOptionId.ScreenShake => ("combat_feel.screen_shake", SettingsOptionLabels.ToggleOnOffText(settings.ScreenShake)),
            SettingsOptionId.ReduceFlashes => ("combat_feel.reduce_flashes", SettingsOptionLabels.ToggleOnOffText(settings.ReduceFlashes)),
            SettingsOptionId.ReduceMotion => ("combat_feel.reduce_motion", SettingsOptionLabels.ToggleOnOffText(settings.ReduceMotion)),
            SettingsOptionId.CameraZoom => ("settings.camera_zoom", GameText.Get(SettingsOptionLabels.ZoomLabelKey(settings.CameraZoomPreset))),
            SettingsOptionId.GraphicsQuality => ("settings.graphics_quality", GameText.Get(SettingsOptionLabels.GraphicsQualityLabelKey(settings.GraphicsQuality ?? settings.EffectiveGraphicsQuality))),
            SettingsOptionId.UiScale => ("settings.ui_scale", GameText.Get(SettingsOptionLabels.UiScaleLabelKey(settings.UiScaleChoice))),
            SettingsOptionId.PixelArt => ("settings.pixel_art", SettingsOptionLabels.ToggleOnOffText(settings.PixelArtMode)),
            SettingsOptionId.PixelScale => ("settings.pixel_scale", SettingsOptionLabels.PixelScaleText(settings.PixelScaleChoice)),
            SettingsOptionId.RealmTitles => ("settings.show_realm_titles", SettingsOptionLabels.ToggleOnOffText(settings.ShowRealmTitles)),
            SettingsOptionId.Language or _ => ("settings.language", GameText.Current.Locale.NativeName),
        };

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
