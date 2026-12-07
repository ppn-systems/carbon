// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using static Carbon.Desktop.Hud.SettingsModalLayout;
using Carbon.Desktop.Abstractions.Configuration;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Minecraft-style Pause &amp; Options hierarchy (<c>[ESC]</c>): Page 0 (<c>Game Menu</c>) with Back to Game, side-by-side
/// Options &amp; Controls, and Back to Title Screen; Page 1 (<c>Options</c>) with 2-column split label/value tiles;
/// Page 2 (<c>Controls</c>) with framed keycaps and actions. No <c>X</c> buttons or navigation ellipses.
/// </summary>
internal sealed class SettingsModalWidget
{
    private const int OptionCount = 10;
    private const int AudioOptionCount = 10;
    private const int AudioSliderCount = 5;
    private const float SliderPadX = 14f;

    private static readonly ColorRgba s_toggleOnFill = new(26, 62, 48, 236);
    private static readonly ColorRgba s_toggleOnHoverFill = new(38, 92, 68, 240);
    private static readonly ColorRgba s_toggleOnValueText = new(120, 226, 150, 255);

    private static readonly string[] s_zoomLabels = ["settings.zoom.wide", "settings.zoom.standard", "settings.zoom.close"];
    private static readonly string[] s_qualityLabels = ["settings.quality.low", "settings.quality.medium", "settings.quality.high"];

    private static readonly string[] s_percentText = BuildPercentText();

    private readonly CachedText _languageButtonText = new();
    private SettingsPage _page = SettingsPage.Menu;
    private bool _confirmingLocalCheats;

    /// <summary>Gets or sets the audio output devices offered by the Output row (empty = system default only).</summary>
    public IReadOnlyList<string> AudioDevices { get; set; } = [];

    /// <summary>Gets the active page of the Settings modal (for tests).</summary>
    internal SettingsPage CurrentPage => _page;

    /// <summary>Gets whether the first-time singleplayer Allow Cheats confirmation dialog is open (tests).</summary>
    internal bool IsConfirmingLocalCheats => _confirmingLocalCheats;

    /// <summary>Selects the Game Menu, Options, or Controls page.</summary>
    /// <param name="page">Target settings page.</param>
    public void SelectTab(SettingsPage page)
    {
        _confirmingLocalCheats = false;
        _page = page is >= SettingsPage.Menu and <= SettingsPage.Audio ? page : SettingsPage.Menu;
    }

    /// <summary>Returns from Options or Controls directly back to Game Menu; returns <see langword="false"/> on Game Menu.</summary>
    public bool HandleEscape()
    {
        if (_confirmingLocalCheats)
        {
            _confirmingLocalCheats = false;
            return true;
        }

        if (_page != SettingsPage.Menu)
        {
            _page = SettingsPage.Menu;
            return true;
        }

        return false;
    }

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight, bool isSingleplayer = false)
    {
        if (_confirmingLocalCheats && _page == SettingsPage.Options && isSingleplayer)
        {
            return true;
        }

        (float ox, float oy, float w, float h) = this.ComputeFrame(viewportWidth, viewportHeight, isSingleplayer);
        return mousePos.X >= ox && mousePos.X <= ox + w && mousePos.Y >= oy && mousePos.Y <= oy + h;
    }

    internal int HitAudioSlider(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (_page != SettingsPage.Audio)
        {
            return -1;
        }

        (float ox, float oy, _, _) = this.ComputeFrame(viewportWidth, viewportHeight);
        for (int idx = 0; idx < AudioSliderCount; idx++)
        {
            if (GetOptionButtonRect(ox, oy, idx / 2, idx % 2).Contains(mousePos))
            {
                return idx;
            }
        }

        return -1;
    }

    internal bool UpdateAudioSlider(int sliderIndex, Vector2 mousePos, UiSettings settings, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (_page != SettingsPage.Audio || sliderIndex is < 0 or >= AudioSliderCount)
        {
            return false;
        }

        (float ox, float oy, _, _) = this.ComputeFrame(viewportWidth, viewportHeight);
        RectangleF rect = GetOptionButtonRect(ox, oy, sliderIndex / 2, sliderIndex % 2);
        int next = SliderValueAt(in rect, mousePos.X);
        if (GetSliderValue(sliderIndex, settings) == next)
        {
            return false;
        }

        SetSliderValue(sliderIndex, settings, next);
        return true;
    }

    public SettingsModalAction HandleClick(
        Vector2 mousePos,
        UiSettings settings,
        int viewportWidth,
        int viewportHeight,
        bool isSingleplayer = false,
        bool localCheatsEnabled = false,
        bool localCheatsUsed = false)
    {
        if (_confirmingLocalCheats && _page == SettingsPage.Options && isSingleplayer)
        {
            RectangleF dialog = GetCheatsConfirmDialogRect(viewportWidth, viewportHeight);
            _confirmingLocalCheats = false;
            return GetCheatsConfirmAcceptRect(in dialog).Contains(mousePos)
                ? SettingsModalAction.ToggleLocalCheats
                : SettingsModalAction.SettingChanged;
        }

        (float ox, float oy, float w, _) = this.ComputeFrame(viewportWidth, viewportHeight, isSingleplayer);

        if (_page == SettingsPage.Menu)
        {
            if (GetMenuBackToGameRect(ox, oy).Contains(mousePos))
            {
                return SettingsModalAction.Resume;
            }

            if (GetMenuOptionsRect(ox, oy).Contains(mousePos))
            {
                _page = SettingsPage.Options;
                return SettingsModalAction.SettingChanged;
            }

            if (GetMenuControlsRect(ox, oy).Contains(mousePos))
            {
                _page = SettingsPage.Controls;
                return SettingsModalAction.SettingChanged;
            }

            if (GetMenuAudioRect(ox, oy).Contains(mousePos))
            {
                _page = SettingsPage.Audio;
                return SettingsModalAction.SettingChanged;
            }

            if (GetMenuLanguageRect(ox, oy).Contains(mousePos))
            {
                CycleLanguage(settings);
                settings.Save();
                return SettingsModalAction.SettingChanged;
            }

            if (GetMenuReturnToTitleRect(ox, oy).Contains(mousePos))
            {
                return SettingsModalAction.ReturnToTitle;
            }

            return SettingsModalAction.None;
        }

        if (GetDoneButtonRect(ox, oy, w, _page, isSingleplayer).Contains(mousePos))
        {
            _page = SettingsPage.Menu;
            return SettingsModalAction.SettingChanged;
        }

        if (_page == SettingsPage.Controls)
        {
            return SettingsModalAction.None;
        }

        if (_page == SettingsPage.Audio)
        {
            return this.HandleAudioClick(mousePos, settings, ox, oy);
        }

        if (isSingleplayer && GetLocalCheatsButtonRect(ox, oy).Contains(mousePos))
        {
            if (!localCheatsEnabled && !localCheatsUsed)
            {
                _confirmingLocalCheats = true;
                return SettingsModalAction.SettingChanged;
            }

            return SettingsModalAction.ToggleLocalCheats;
        }

        for (int idx = 0; idx < OptionCount; idx++)
        {
            int row = idx / 2;
            int col = idx % 2;
            if (!GetOptionButtonRect(ox, oy, row, col).Contains(mousePos))
            {
                continue;
            }

            switch (idx)
            {
                case 0:
                    settings.ShowMinimap = !settings.ShowMinimap;
                    break;
                case 1:
                    settings.ShowCombatNumbers = !settings.ShowCombatNumbers;
                    break;
                case 2:
                    settings.ScreenShake = !settings.ScreenShake;
                    break;
                case 3:
                    settings.ReduceFlashes = !settings.ReduceFlashes;
                    break;
                case 4:
                    settings.CameraZoomPreset = NextCameraZoomPreset(settings.CameraZoomPreset);
                    settings.Save();
                    return SettingsModalAction.ZoomChanged;
                case 5:
                    GraphicsQuality next = NextGraphicsQuality(settings.GraphicsQuality ?? settings.EffectiveGraphicsQuality);
                    settings.GraphicsQuality = next;
                    settings.EffectiveGraphicsQuality = next;
                    break;
                case 6:
                    settings.UiScaleChoice = NextUiScaleChoice(settings.UiScaleChoice);
                    break;
                case 8:
                    settings.PixelArtMode = !settings.PixelArtMode;
                    break;
                case 9:
                    settings.PixelScaleChoice = NextPixelScaleChoice(settings.PixelScaleChoice);
                    break;
                default:
                    CycleLanguage(settings);
                    break;
            }

            settings.Save();
            return SettingsModalAction.SettingChanged;
        }

        return SettingsModalAction.None;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        UiSettings settings,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        bool isSingleplayer = false,
        bool localCheatsEnabled = false)
    {
        if (_confirmingLocalCheats && _page == SettingsPage.Options && isSingleplayer)
        {
            RectangleF dialog = GetCheatsConfirmDialogRect(viewportWidth, viewportHeight);
            skin.DrawCard(spriteBatch, in dialog, UiPalette.BorderActive);
            RectangleF acceptBtn = GetCheatsConfirmAcceptRect(in dialog);
            bool acceptHover = mouseScreenPos.HasValue && acceptBtn.Contains(mouseScreenPos.Value);
            skin.DrawButton(
                spriteBatch,
                in acceptBtn,
                acceptHover ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill,
                UiPalette.ConfirmBorder);
            DrawNeutralMenuButton(spriteBatch, skin, GetCheatsConfirmCancelRect(in dialog), mouseScreenPos);
            return;
        }

        (float ox, float oy, float w, _) = this.ComputeFrame(viewportWidth, viewportHeight, isSingleplayer);

        if (_page == SettingsPage.Menu)
        {
            RectangleF backBtn = GetMenuBackToGameRect(ox, oy);
            bool backHover = mouseScreenPos.HasValue && backBtn.Contains(mouseScreenPos.Value);
            skin.DrawButton(
                spriteBatch,
                in backBtn,
                backHover ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill,
                UiPalette.ConfirmBorder);

            DrawNeutralMenuButton(spriteBatch, skin, GetMenuOptionsRect(ox, oy), mouseScreenPos);
            DrawNeutralMenuButton(spriteBatch, skin, GetMenuAudioRect(ox, oy), mouseScreenPos);
            DrawNeutralMenuButton(spriteBatch, skin, GetMenuControlsRect(ox, oy), mouseScreenPos);
            DrawNeutralMenuButton(spriteBatch, skin, GetMenuLanguageRect(ox, oy), mouseScreenPos);
            DrawNeutralMenuButton(spriteBatch, skin, GetMenuReturnToTitleRect(ox, oy), mouseScreenPos);
            return;
        }

        if (_page == SettingsPage.Audio)
        {
            DrawAudioSkin(spriteBatch, skin, settings, ox, oy, mouseScreenPos);
        }
        else if (_page == SettingsPage.Options)
        {
            for (int idx = 0; idx < OptionCount; idx++)
            {
                RectangleF rect = GetOptionButtonRect(ox, oy, idx / 2, idx % 2);
                bool hover = mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value);
                if (TryGetToggleState(idx, settings, out bool on))
                {
                    DrawToggleButton(spriteBatch, skin, in rect, on, hover);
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

            if (isSingleplayer)
            {
                RectangleF cheatsRect = GetLocalCheatsButtonRect(ox, oy);
                bool cheatsHover = mouseScreenPos.HasValue && cheatsRect.Contains(mouseScreenPos.Value);
                DrawToggleButton(spriteBatch, skin, in cheatsRect, localCheatsEnabled, cheatsHover);
            }
        }
        else
        {
            skin.DrawCard(spriteBatch, new RectangleF(ox + 10f, oy + 52f, ControlsPanelW - 20f, ControlsCardHeight), UiPalette.BorderSubtle, bodyAlpha: 215);
            DrawKeycapColumn(spriteBatch, skin, ox + 28f, oy, 112f, ControlBindings.Gameplay.Length);
            DrawKeycapColumn(spriteBatch, skin, ox + 344f, oy, 68f, ControlBindings.Menus.Length);
        }

        RectangleF doneRect = GetDoneButtonRect(ox, oy, w, _page, isSingleplayer);
        bool hoverDone = mouseScreenPos.HasValue && doneRect.Contains(mouseScreenPos.Value);
        skin.DrawButton(
            spriteBatch,
            in doneRect,
            hoverDone ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill,
            UiPalette.ConfirmBorder);
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        UiSettings settings,
        int viewportWidth,
        int viewportHeight,
        bool isSingleplayer = false,
        bool showTitle = true,
        bool localCheatsEnabled = false)
    {
        ColorRgba black = UiPalette.TextOutline;
        if (_confirmingLocalCheats && _page == SettingsPage.Options && isSingleplayer)
        {
            RectangleF dialog = GetCheatsConfirmDialogRect(viewportWidth, viewportHeight);
            RectangleF titleBand = new(dialog.X + 16f, dialog.Y + 12f, dialog.Width - 32f, 32f);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("settings.cheats_confirm_title"), in titleBand, UiPalette.TextWarm, black, 1.15f);

            TextLayoutOptions wrap = new(dialog.Width - 44f, wordWrap: true);
            spriteBatch.DrawOutlinedString(
                font,
                GameText.Get("settings.cheats_confirm_body"),
                new Vector2(dialog.X + 22f, dialog.Y + 56f),
                in wrap,
                UiPalette.TextPrimary,
                black,
                1,
                0.95f);

            DrawCenteredMenuLabel(spriteBatch, font, GameText.Get("settings.cheats_confirm_accept"), GetCheatsConfirmAcceptRect(in dialog), black);
            DrawCenteredMenuLabel(spriteBatch, font, GameText.Get("settings.cheats_confirm_cancel"), GetCheatsConfirmCancelRect(in dialog), black);
            return;
        }

        (float ox, float oy, float w, _) = this.ComputeFrame(viewportWidth, viewportHeight, isSingleplayer);

        if (showTitle)
        {
            string headingKey = _page switch
            {
                SettingsPage.Options => "settings.title",
                SettingsPage.Controls => "settings.controls_title",
                SettingsPage.Audio => "settings.audio_title",
                SettingsPage.Menu or _ => "settings.game_menu",
            };
            RectangleF titleBand = new(ox + 10f, oy + 6f, w - 20f, 32f);
            float titleScale = _page == SettingsPage.Menu ? 1.25f : 1.15f;
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(headingKey), in titleBand, UiPalette.TextWarm, black, titleScale);
        }

        if (_page == SettingsPage.Menu)
        {
            DrawCenteredMenuLabel(spriteBatch, font, GameText.Get("settings.back_to_game"), GetMenuBackToGameRect(ox, oy), black);
            DrawCenteredMenuLabel(spriteBatch, font, GameText.Get("menu.options"), GetMenuOptionsRect(ox, oy), black);
            DrawCenteredMenuLabel(spriteBatch, font, GameText.Get("options.music_sounds"), GetMenuAudioRect(ox, oy), black);
            DrawCenteredMenuLabel(spriteBatch, font, GameText.Get("options.controls"), GetMenuControlsRect(ox, oy), black);
            string langText = _languageButtonText.Format("settings.language_button", new TextArg("name", GameText.Current.Locale.NativeName));
            DrawCenteredMenuLabel(spriteBatch, font, langText, GetMenuLanguageRect(ox, oy), black);
            DrawCenteredMenuLabel(spriteBatch, font, GameText.Get(isSingleplayer ? "settings.save_and_quit" : "settings.return_to_title"), GetMenuReturnToTitleRect(ox, oy), black);
            return;
        }

        if (_page == SettingsPage.Audio)
        {
            this.DrawAudioText(spriteBatch, font, settings, ox, oy);
        }
        else if (_page == SettingsPage.Options)
        {
            for (int idx = 0; idx < OptionCount; idx++)
            {
                RectangleF rect = GetOptionButtonRect(ox, oy, idx / 2, idx % 2);
                (string labelKey, string valueText) = ResolveOptionParts(idx, settings);
                string labelText = GameText.Get(labelKey);
                bool isToggle = TryGetToggleState(idx, settings, out bool toggleOn);
                DrawOptionTileText(spriteBatch, font, in rect, labelText, valueText, isToggle, toggleOn, black);
            }

            if (isSingleplayer)
            {
                RectangleF cheatsRect = GetLocalCheatsButtonRect(ox, oy);
                string labelText = GameText.Get("singleplayer.field.allow_cheats");
                string valueText = GameText.Get(localCheatsEnabled ? "settings.on" : "settings.off");
                DrawOptionTileText(spriteBatch, font, in cheatsRect, labelText, valueText, isToggle: true, localCheatsEnabled, black);
            }
        }
        else
        {
            spriteBatch.DrawOutlinedString(font, GameText.Get("settings.section.combat"), new Vector2(ox + 28f, oy + 64f), UiPalette.TextWarm, black, 1, 1f);
            spriteBatch.DrawOutlinedString(font, GameText.Get("settings.section.menus"), new Vector2(ox + 344f, oy + 64f), UiPalette.TextWarm, black, 1, 1f);

            DrawControlColumnText(spriteBatch, font, black, ox + 28f, oy, 112f, 180f, ControlBindings.Gameplay);
            DrawControlColumnText(spriteBatch, font, black, ox + 344f, oy, 68f, 204f, ControlBindings.Menus);
        }

        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("settings.done"), GetDoneButtonRect(ox, oy, w, _page, isSingleplayer), UiPalette.TextPrimary, black, 1f);
    }

    /// <summary>Cycles camera zoom preset: Wide -&gt; Standard -&gt; Close -&gt; Wide.</summary>
    internal static int NextCameraZoomPreset(int current) =>
        Math.Clamp(current + 1 >= s_zoomLabels.Length ? 0 : Math.Max(0, current + 1), 0, s_zoomLabels.Length - 1);

    /// <summary>Gets the localization key for camera zoom <paramref name="preset"/>.</summary>
    internal static string ZoomLabelKey(int preset) =>
        s_zoomLabels[Math.Clamp(preset, 0, s_zoomLabels.Length - 1)];

    /// <summary>Cycles graphics quality preset: Low -&gt; Medium -&gt; High -&gt; Low.</summary>
    internal static GraphicsQuality NextGraphicsQuality(GraphicsQuality current) =>
        (GraphicsQuality)(((int)current + 1) % s_qualityLabels.Length);

    /// <summary>Gets the localization key for graphics quality <paramref name="quality"/>.</summary>
    internal static string GraphicsQualityLabelKey(GraphicsQuality quality) =>
        s_qualityLabels[Math.Clamp((int)quality, 0, s_qualityLabels.Length - 1)];

    /// <summary>Cycles UI scale: Auto -&gt; 1 -&gt; 1.25 -&gt; 1.5 -&gt; 2 -&gt; Auto.</summary>
    internal static float? NextUiScaleChoice(float? current)
    {
        if (current is not float value)
        {
            return UiScale.Presets[0];
        }

        for (int i = 0; i < UiScale.Presets.Length - 1; i++)
        {
            if (MathF.Abs(value - UiScale.Presets[i]) < 0.01f)
            {
                return UiScale.Presets[i + 1];
            }
        }

        return null;
    }

    /// <summary>Cycles pixel scale: Auto -&gt; 2 -&gt; 3 -&gt; 4 -&gt; Auto.</summary>
    internal static int? NextPixelScaleChoice(int? current) => current switch
    {
        null => 2,
        2 => 3,
        3 => 4,
        _ => null,
    };

    /// <summary>Gets the localization key for UI scale <paramref name="choice"/>.</summary>
    internal static string UiScaleLabelKey(float? choice) => choice switch
    {
        null => "settings.ui_scale.auto",
        <= 1.05f => "settings.ui_scale.x1",
        <= 1.3f => "settings.ui_scale.x1_25",
        <= 1.6f => "settings.ui_scale.x1_5",
        _ => "settings.ui_scale.x2",
    };

    internal static RectangleF GetMenuBackToGameRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = OriginFor(MenuPanelW, MenuPanelH, viewportWidth, viewportHeight);
        return GetMenuBackToGameRect(ox, oy);
    }

    internal static RectangleF GetMenuOptionsRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = OriginFor(MenuPanelW, MenuPanelH, viewportWidth, viewportHeight);
        return GetMenuOptionsRect(ox, oy);
    }

    internal static RectangleF GetMenuControlsRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = OriginFor(MenuPanelW, MenuPanelH, viewportWidth, viewportHeight);
        return GetMenuControlsRect(ox, oy);
    }

    internal static RectangleF GetMenuAudioRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = OriginFor(MenuPanelW, MenuPanelH, viewportWidth, viewportHeight);
        return GetMenuAudioRect(ox, oy);
    }

    internal static RectangleF GetMenuLanguageRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = OriginFor(MenuPanelW, MenuPanelH, viewportWidth, viewportHeight);
        return GetMenuLanguageRect(ox, oy);
    }

    /// <summary>Gets the Audio page row <paramref name="index"/> rectangle (tests).</summary>
    internal static RectangleF GetAudioRowRectForTesting(int viewportWidth, int viewportHeight, int index)
    {
        (float ox, float oy) = OriginFor(OptionsPanelW, OptionsPanelH, viewportWidth, viewportHeight);
        return GetOptionButtonRect(ox, oy, index / 2, index % 2);
    }

    internal static RectangleF GetMenuReturnToTitleRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = OriginFor(MenuPanelW, MenuPanelH, viewportWidth, viewportHeight);
        return GetMenuReturnToTitleRect(ox, oy);
    }

    internal static RectangleF GetDoneButtonRectForTesting(int viewportWidth, int viewportHeight, bool controlsPage, bool isSingleplayer = false)
    {
        float w = controlsPage ? ControlsPanelW : OptionsPanelW;
        float h = controlsPage ? ControlsPanelH : (isSingleplayer ? OptionsSingleplayerPanelH : OptionsPanelH);
        (float ox, float oy) = OriginFor(w, h, viewportWidth, viewportHeight);
        return GetDoneButtonRect(ox, oy, w, controlsPage ? SettingsPage.Controls : SettingsPage.Options, isSingleplayer);
    }

    internal static RectangleF GetLocalCheatsButtonRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = OriginFor(OptionsPanelW, OptionsSingleplayerPanelH, viewportWidth, viewportHeight);
        return GetLocalCheatsButtonRect(ox, oy);
    }

    internal static RectangleF GetCheatsConfirmAcceptRectForTesting(int viewportWidth, int viewportHeight)
    {
        RectangleF dialog = GetCheatsConfirmDialogRect(viewportWidth, viewportHeight);
        return GetCheatsConfirmAcceptRect(in dialog);
    }

    internal static RectangleF GetCheatsConfirmCancelRectForTesting(int viewportWidth, int viewportHeight)
    {
        RectangleF dialog = GetCheatsConfirmDialogRect(viewportWidth, viewportHeight);
        return GetCheatsConfirmCancelRect(in dialog);
    }

    private (float Ox, float Oy, float Width, float Height) ComputeFrame(int viewportWidth, int viewportHeight, bool isSingleplayer = false) =>
        Frame(_page, viewportWidth, viewportHeight, isSingleplayer);

    private static void DrawToggleButton(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF rect, bool on, bool hover)
    {
        ColorRgba fill = on
            ? (hover ? s_toggleOnHoverFill : s_toggleOnFill)
            : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill);
        ColorRgba border = hover
            ? UiPalette.BorderActive
            : (on ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
        skin.DrawButton(spriteBatch, in rect, fill, border);
    }

    private static void DrawOptionTileText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in RectangleF rect,
        string labelText,
        string valueText,
        bool isToggle,
        bool toggleOn,
        ColorRgba black)
    {
        const float padX = 14f;
        ColorRgba labelColor = isToggle && !toggleOn ? UiPalette.TextMuted : UiPalette.TextPrimary;
        ColorRgba valueColor = isToggle
            ? (toggleOn ? s_toggleOnValueText : UiPalette.TextMuted)
            : UiPalette.TextWarm;

        TextMeasureOutcome valMeasure = font.MeasureString(valueText, TextLayoutOptions.Default, 1f);
        TextMeasureOutcome lblMeasure = font.MeasureString(labelText, TextLayoutOptions.Default, 1f);
        float textY = rect.Y + MathF.Floor((rect.Height - MathF.Max(lblMeasure.Height, valMeasure.Height)) * 0.5f);
        float valueX = rect.Right - padX - valMeasure.Width;
        float maxLabelW = MathF.Max(0f, valueX - (rect.X + padX) - 10f);

        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            labelText,
            new Vector2(rect.X + padX, textY),
            maxLabelW,
            labelColor,
            black,
            1f);
        spriteBatch.DrawOutlinedString(
            font,
            valueText,
            new Vector2(valueX, textY),
            valueColor,
            black,
            1,
            1f);
    }

    private static void DrawNeutralMenuButton(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF rect, Vector2? mouseScreenPos)
    {
        bool hover = mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value);
        skin.DrawButton(
            spriteBatch,
            in rect,
            hover ? UiPalette.SlotHoverFill : UiPalette.CardFill,
            hover ? UiPalette.BorderActive : UiPalette.BorderOuter);
    }

    private static void DrawKeycapColumn(SpriteBatch spriteBatch, NineSliceUiSkin skin, float colX, float oy, float keyW, int rowCount)
    {
        for (int i = 0; i < rowCount; i++)
        {
            RectangleF cap = new(colX, oy + ControlsFirstRowY + (i * ControlsRowStep), keyW, 24f);
            skin.DrawInset(spriteBatch, in cap, UiPalette.SlotFill, UiPalette.BorderSubtle);
        }
    }

    private static void DrawControlColumnText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ColorRgba outline,
        float colX,
        float oy,
        float keyW,
        float actionW,
        ReadOnlySpan<ControlBinding> rows)
    {
        float actionX = colX + keyW + 10f;
        Span<char> scratch = stackalloc char[256];
        for (int i = 0; i < rows.Length; i++)
        {
            float y = oy + ControlsFirstRowY + (i * ControlsRowStep);
            RectangleF cap = new(colX, y, keyW, 24f);
            NineSliceUiSkin.DrawCenteredTruncatedText(
                spriteBatch,
                font,
                GameText.Get(rows[i].KeyLabel),
                in cap,
                keyW - 8f,
                UiPalette.TextWarm,
                outline,
                0.90f);

            ReadOnlySpan<char> actionText = NineSliceUiSkin.TruncateToWidth(font, GameText.Get(rows[i].ActionLabel).AsSpan(), actionW, scratch, out TextMeasureOutcome actionMeasure, 1f);
            spriteBatch.DrawOutlinedString(
                font,
                actionText,
                new Vector2(actionX, y + MathF.Floor((24f - actionMeasure.Height) * 0.5f)),
                UiPalette.TextPrimary,
                outline,
                1,
                1f);
        }
    }

    private static bool TryGetToggleState(int idx, UiSettings settings, out bool on)
    {
        switch (idx)
        {
            case 0:
                on = settings.ShowMinimap;
                return true;
            case 1:
                on = settings.ShowCombatNumbers;
                return true;
            case 2:
                on = settings.ScreenShake;
                return true;
            case 3:
                on = settings.ReduceFlashes;
                return true;
            case 8:
                on = settings.PixelArtMode;
                return true;
            default:
                on = false;
                return false;
        }
    }

    private static (string LabelKey, string ValueText) ResolveOptionParts(int idx, UiSettings settings) => idx switch
    {
        0 => ("settings.show_minimap", GameText.Get(settings.ShowMinimap ? "settings.on" : "settings.off")),
        1 => ("settings.show_combat_numbers", GameText.Get(settings.ShowCombatNumbers ? "settings.on" : "settings.off")),
        2 => ("combat_feel.screen_shake", GameText.Get(settings.ScreenShake ? "settings.on" : "settings.off")),
        3 => ("combat_feel.reduce_flashes", GameText.Get(settings.ReduceFlashes ? "settings.on" : "settings.off")),
        4 => ("settings.camera_zoom", GameText.Get(ZoomLabelKey(settings.CameraZoomPreset))),
        5 => ("settings.graphics_quality", GameText.Get(GraphicsQualityLabelKey(settings.GraphicsQuality ?? settings.EffectiveGraphicsQuality))),
        6 => ("settings.ui_scale", GameText.Get(UiScaleLabelKey(settings.UiScaleChoice))),
        8 => ("settings.pixel_art", GameText.Get(settings.PixelArtMode ? "settings.on" : "settings.off")),
        9 => ("settings.pixel_scale", settings.PixelScaleChoice is { } pixelScale ? s_percentText[Math.Clamp(pixelScale, 0, 100)] : GameText.Get("settings.ui_scale.auto")),
        _ => ("settings.language", GameText.Current.Locale.NativeName),
    };

    /// <summary>Maps a click x on a slider row to a volume (<c>0..100</c>, steps of 5).</summary>
    internal static int SliderValueAt(in RectangleF row, float mouseX)
    {
        float t = (mouseX - (row.X + SliderPadX)) / MathF.Max(1f, row.Width - (2f * SliderPadX));
        return Math.Clamp((int)MathF.Round(Math.Clamp(t, 0f, 1f) * 20f) * 5, 0, 100);
    }

    /// <summary>Cycles the output device: default → each listed device → default.</summary>
    internal static string NextAudioDevice(string current, IReadOnlyList<string> devices)
    {
        if (devices.Count == 0)
        {
            return string.Empty;
        }

        if (string.IsNullOrEmpty(current))
        {
            return devices[0];
        }

        for (int i = 0; i < devices.Count; i++)
        {
            if (string.Equals(devices[i], current, StringComparison.Ordinal))
            {
                return i + 1 < devices.Count ? devices[i + 1] : string.Empty;
            }
        }

        return string.Empty;
    }

    private static string[] BuildPercentText()
    {
        string[] text = new string[101];
        for (int i = 0; i <= 100; i++)
        {
            text[i] = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return text;
    }

    private static int GetSliderValue(int idx, UiSettings settings) => idx switch
    {
        0 => settings.MasterVolume,
        1 => settings.MusicVolume,
        2 => settings.SfxVolume,
        3 => settings.AmbienceVolume,
        _ => settings.UiVolume,
    };

    private static void SetSliderValue(int idx, UiSettings settings, int value)
    {
        switch (idx)
        {
            case 0:
                settings.MasterVolume = value;
                break;
            case 1:
                settings.MusicVolume = value;
                break;
            case 2:
                settings.SfxVolume = value;
                break;
            case 3:
                settings.AmbienceVolume = value;
                break;
            default:
                settings.UiVolume = value;
                break;
        }
    }

    private static bool TryGetAudioToggle(int idx, UiSettings settings, out bool on)
    {
        switch (idx)
        {
            case 5:
                on = settings.MusicEnabled;
                return true;
            case 6:
                on = settings.MuteAll;
                return true;
            case 7:
                on = settings.MuteWhenUnfocused;
                return true;
            case 8:
                on = settings.CombatMusic;
                return true;
            default:
                on = false;
                return false;
        }
    }

    private static string AudioLabelKey(int idx) => idx switch
    {
        0 => "settings.audio.master",
        1 => "settings.audio.music_volume",
        2 => "settings.audio.sfx",
        3 => "settings.audio.ambience",
        4 => "settings.audio.ui",
        5 => "settings.audio.music",
        6 => "settings.audio.mute_all",
        7 => "settings.audio.mute_unfocused",
        8 => "settings.audio.combat_music",
        _ => "settings.audio.device",
    };

    private static void DrawAudioSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, UiSettings settings, float ox, float oy, Vector2? mouseScreenPos)
    {
        for (int idx = 0; idx < AudioOptionCount; idx++)
        {
            RectangleF rect = GetOptionButtonRect(ox, oy, idx / 2, idx % 2);
            bool hover = mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value);
            if (TryGetAudioToggle(idx, settings, out bool on))
            {
                skin.DrawButton(
                    spriteBatch,
                    in rect,
                    on ? (hover ? s_toggleOnHoverFill : s_toggleOnFill) : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill),
                    hover ? UiPalette.BorderActive : (on ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle));
                continue;
            }

            skin.DrawButton(
                spriteBatch,
                in rect,
                hover ? UiPalette.SlotHoverFill : UiPalette.CardFill,
                hover ? UiPalette.BorderActive : UiPalette.BorderOuter);
            if (idx < AudioSliderCount)
            {
                float trackW = rect.Width - (2f * SliderPadX);
                RectangleF track = new(rect.X + SliderPadX, rect.Bottom - 11f, trackW, 5f);
                RectangleF fill = new(track.X, track.Y, MathF.Round(trackW * GetSliderValue(idx, settings) / 100f), track.Height);
                skin.DrawInset(spriteBatch, in track, UiPalette.SlotFill, UiPalette.BorderSubtle);
                if (fill.Width > 0f)
                {
                    skin.DrawInset(spriteBatch, in fill, s_toggleOnHoverFill, UiPalette.ConfirmBorder);
                }
            }
        }
    }

    private SettingsModalAction HandleAudioClick(Vector2 mousePos, UiSettings settings, float ox, float oy)
    {
        for (int idx = 0; idx < AudioOptionCount; idx++)
        {
            RectangleF rect = GetOptionButtonRect(ox, oy, idx / 2, idx % 2);
            if (!rect.Contains(mousePos))
            {
                continue;
            }

            switch (idx)
            {
                case < AudioSliderCount:
                    SetSliderValue(idx, settings, SliderValueAt(in rect, mousePos.X));
                    break;
                case 5:
                    settings.MusicEnabled = !settings.MusicEnabled;
                    break;
                case 6:
                    settings.MuteAll = !settings.MuteAll;
                    break;
                case 7:
                    settings.MuteWhenUnfocused = !settings.MuteWhenUnfocused;
                    break;
                case 8:
                    settings.CombatMusic = !settings.CombatMusic;
                    break;
                default:
                    settings.AudioDevice = NextAudioDevice(settings.AudioDevice, this.AudioDevices);
                    break;
            }

            settings.Save();
            return SettingsModalAction.SettingChanged;
        }

        return SettingsModalAction.None;
    }

    private void DrawAudioText(SpriteBatch spriteBatch, BitmapFont font, UiSettings settings, float ox, float oy)
    {
        ColorRgba black = UiPalette.TextOutline;
        Span<char> valueScratch = stackalloc char[128];
        for (int idx = 0; idx < AudioOptionCount; idx++)
        {
            RectangleF rect = GetOptionButtonRect(ox, oy, idx / 2, idx % 2);
            bool isToggle = TryGetAudioToggle(idx, settings, out bool on);
            string valueText = idx < AudioSliderCount
                ? s_percentText[Math.Clamp(GetSliderValue(idx, settings), 0, 100)]
                : isToggle
                    ? GameText.Get(on ? "settings.on" : "settings.off")
                    : string.IsNullOrEmpty(settings.AudioDevice) ? GameText.Get("settings.audio.device_default") : settings.AudioDevice;
            ColorRgba labelColor = isToggle && !on ? UiPalette.TextMuted : UiPalette.TextPrimary;
            ColorRgba valueColor = isToggle ? (on ? s_toggleOnValueText : UiPalette.TextMuted) : UiPalette.TextWarm;
            float lift = idx < AudioSliderCount ? 5f : 0f;

            string labelText = GameText.Get(AudioLabelKey(idx));
            TextMeasureOutcome lblMeasure = font.MeasureString(labelText, TextLayoutOptions.Default, 1f);
            float maxValueW = (rect.Width * 0.5f) - SliderPadX;
            ReadOnlySpan<char> shownValue = NineSliceUiSkin.TruncateToWidth(font, valueText.AsSpan(), maxValueW, valueScratch, out TextMeasureOutcome valMeasure, 1f);
            float textY = rect.Y + MathF.Floor((rect.Height - MathF.Max(lblMeasure.Height, valMeasure.Height)) * 0.5f) - lift;
            float valueX = rect.Right - SliderPadX - valMeasure.Width;
            float maxLabelW = MathF.Max(0f, valueX - (rect.X + SliderPadX) - 10f);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, labelText, new Vector2(rect.X + SliderPadX, textY), maxLabelW, labelColor, black, 1f);
            spriteBatch.DrawOutlinedString(font, shownValue, new Vector2(valueX, textY), valueColor, black, 1, 1f);
        }
    }

    private static void DrawCenteredMenuLabel(SpriteBatch spriteBatch, BitmapFont font, string text, RectangleF rect, ColorRgba outline) =>
        NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, text, in rect, rect.Width - 16f, UiPalette.TextPrimary, outline, 1f);

    private static void CycleLanguage(UiSettings settings)
    {
        ILocalizer localizer = GameText.Current;
        if (localizer.SetLanguage(NextLocaleCode(localizer)))
        {
            settings.Language = localizer.Language;
        }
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
