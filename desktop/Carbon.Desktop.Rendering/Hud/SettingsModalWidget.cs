// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Hud;

/// <summary>
/// Minecraft-style Pause &amp; Options hierarchy (<c>[ESC]</c>): Page 0 (<c>Game Menu</c>) with Back to Game, Options, and
/// Back to Title Screen; Page 1 (<c>Options</c>) with a 2-column button grid and Controls button; Page 2 (<c>Controls</c>)
/// keybind reference. No <c>X</c> close buttons; Escape steps cleanly back through pages.
/// </summary>
internal sealed class SettingsModalWidget
{
    private enum SettingsPage : byte
    {
        Menu = 0,
        Options = 1,
        Controls = 2,
    }

    private const float MenuPanelW = 440f;
    private const float MenuPanelH = 264f;
    private const float SubPanelW = 560f;
    private const float SubPanelH = 408f;

    private static readonly (string KeyLabel, string ActionLabel)[] s_controlsLeft =
    [
        ("settings.key.move", "settings.action.move"),
        ("settings.key.sprint", "settings.action.sprint"),
        ("settings.key.attack", "settings.action.attack"),
        ("settings.key.select_slot", "settings.action.select_slot"),
        ("settings.key.lock_target", "settings.action.lock_target"),
        ("settings.key.class_skills", "settings.action.class_skills"),
        ("settings.key.rest", "settings.action.rest"),
    ];

    private static readonly (string KeyLabel, string ActionLabel)[] s_controlsRight =
    [
        ("settings.key.pickup", "settings.action.pickup"),
        ("settings.key.inventory", "settings.action.inventory"),
        ("settings.key.character", "settings.action.character"),
        ("settings.key.craft", "settings.action.craft"),
        ("settings.key.repair", "settings.action.repair"),
        ("settings.key.map", "settings.action.map"),
        ("settings.key.menu", "settings.action.menu"),
    ];

    private static readonly string[] s_zoomLabels = ["settings.zoom.wide", "settings.zoom.standard", "settings.zoom.close"];
    private static readonly string[] s_qualityLabels = ["settings.quality.low", "settings.quality.medium", "settings.quality.high"];

    private SettingsPage _page = SettingsPage.Menu;

    /// <summary>Selects the Game Menu (<c>0</c>), Options (<c>1</c>), or Controls (<c>2</c>) page.</summary>
    public void SelectTab(int tab) => _page = (SettingsPage)Math.Clamp(tab, 0, 2);

    /// <summary>Steps back one level inside the Pause menu; returns <see langword="false"/> if on the root page.</summary>
    public bool HandleEscape()
    {
        if (_page == SettingsPage.Controls)
        {
            _page = SettingsPage.Options;
            return true;
        }

        if (_page == SettingsPage.Options)
        {
            _page = SettingsPage.Menu;
            return true;
        }

        return false;
    }

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, float w, float h) = this.ComputeFrame(viewportWidth, viewportHeight);
        return mousePos.X >= ox && mousePos.X <= ox + w && mousePos.Y >= oy && mousePos.Y <= oy + h;
    }

    public SettingsModalAction HandleClick(Vector2 mousePos, UiSettings settings, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, _, _) = this.ComputeFrame(viewportWidth, viewportHeight);

        if (_page == SettingsPage.Menu)
        {
            if (GetMenuButtonRect(ox, oy, 0).Contains(mousePos))
            {
                return SettingsModalAction.Resume;
            }

            if (GetMenuButtonRect(ox, oy, 1).Contains(mousePos))
            {
                _page = SettingsPage.Options;
                return SettingsModalAction.SettingChanged;
            }

            if (GetMenuButtonRect(ox, oy, 2).Contains(mousePos))
            {
                return SettingsModalAction.ReturnToTitle;
            }

            return SettingsModalAction.None;
        }

        if (GetDoneButtonRect(ox, oy).Contains(mousePos))
        {
            _page = _page == SettingsPage.Controls ? SettingsPage.Options : SettingsPage.Menu;
            return SettingsModalAction.SettingChanged;
        }

        if (_page == SettingsPage.Controls)
        {
            return SettingsModalAction.None;
        }

        if (GetControlsButtonRect(ox, oy).Contains(mousePos))
        {
            _page = SettingsPage.Controls;
            return SettingsModalAction.SettingChanged;
        }

        for (int idx = 0; idx < 8; idx++)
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
                    settings.CameraZoomPreset = (settings.CameraZoomPreset + 1) % s_zoomLabels.Length;
                    settings.Save();
                    return SettingsModalAction.ZoomChanged;
                case 5:
                    settings.GraphicsQuality = (GraphicsQuality)(((int)settings.EffectiveGraphicsQuality + 1) % s_qualityLabels.Length);
                    break;
                case 6:
                    settings.UiScaleChoice = NextUiScaleChoice(settings.UiScaleChoice);
                    break;
                default:
                    ILocalizer localizer = GameText.Current;
                    if (localizer.SetLanguage(NextLocaleCode(localizer)))
                    {
                        settings.Language = localizer.Language;
                    }

                    break;
            }

            settings.Save();
            return SettingsModalAction.SettingChanged;
        }

        return SettingsModalAction.None;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        CarbonUiSkin skin,
        UiSettings settings,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        (float ox, float oy, float w, float h) = this.ComputeFrame(viewportWidth, viewportHeight);
        skin.DrawWindow(spriteBatch, new RectangleF(ox, oy, w, h), CarbonUiPalette.BorderOuter, bodyAlpha: 248);

        if (_page == SettingsPage.Menu)
        {
            for (int i = 0; i < 3; i++)
            {
                RectangleF rect = GetMenuButtonRect(ox, oy, i);
                bool hover = mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value);
                ColorRgba fill = i == 0
                    ? (hover ? new ColorRgba(44, 114, 82, 245) : CarbonUiPalette.ConfirmFill)
                    : (hover ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.CardFill);
                ColorRgba border = i == 0
                    ? CarbonUiPalette.ConfirmBorder
                    : (hover ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderOuter);
                skin.DrawButton(spriteBatch, in rect, fill, border);
            }

            return;
        }

        if (_page == SettingsPage.Options)
        {
            _ = settings;
            for (int idx = 0; idx < 8; idx++)
            {
                RectangleF rect = GetOptionButtonRect(ox, oy, idx / 2, idx % 2);
                bool hover = mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value);
                skin.DrawButton(
                    spriteBatch,
                    in rect,
                    hover ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.CardFill,
                    hover ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderOuter);
            }

            RectangleF controlsRect = GetControlsButtonRect(ox, oy);
            bool hoverControls = mouseScreenPos.HasValue && controlsRect.Contains(mouseScreenPos.Value);
            skin.DrawButton(
                spriteBatch,
                in controlsRect,
                hoverControls ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.CardFill,
                hoverControls ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderOuter);
        }
        else
        {
            skin.DrawCard(spriteBatch, new RectangleF(ox + 20f, oy + 56f, SubPanelW - 40f, 272f), CarbonUiPalette.BorderSubtle, bodyAlpha: 238);
        }

        RectangleF doneRect = GetDoneButtonRect(ox, oy);
        bool hoverDone = mouseScreenPos.HasValue && doneRect.Contains(mouseScreenPos.Value);
        skin.DrawButton(
            spriteBatch,
            in doneRect,
            hoverDone ? new ColorRgba(44, 114, 82, 245) : CarbonUiPalette.ConfirmFill,
            CarbonUiPalette.ConfirmBorder);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, UiSettings settings, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, float w, _) = this.ComputeFrame(viewportWidth, viewportHeight);
        ColorRgba black = CarbonUiPalette.TextOutline;

        string headingKey = _page switch
        {
            SettingsPage.Options => "settings.title",
            SettingsPage.Controls => "settings.controls_title",
            SettingsPage.Menu or _ => "settings.game_menu",
        };
        RectangleF titleBand = new(ox + 20f, oy + 14f, w - 40f, 28f);
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(headingKey), in titleBand, CarbonUiPalette.TextWarm, black, 1.15f);

        if (_page == SettingsPage.Menu)
        {
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("settings.back_to_game"), GetMenuButtonRect(ox, oy, 0), CarbonUiPalette.TextPrimary, black, 1f);
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("settings.options_btn"), GetMenuButtonRect(ox, oy, 1), CarbonUiPalette.TextPrimary, black, 1f);
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("settings.return_to_title"), GetMenuButtonRect(ox, oy, 2), CarbonUiPalette.TextPrimary, black, 1f);
            return;
        }

        if (_page == SettingsPage.Options)
        {
            for (int idx = 0; idx < 8; idx++)
            {
                RectangleF rect = GetOptionButtonRect(ox, oy, idx / 2, idx % 2);
                string text = FormatOptionText(idx, settings);
                CarbonUiSkin.DrawCenteredText(
                    spriteBatch,
                    font,
                    CarbonUiSkin.TruncateToWidth(font, text, rect.Width - 12f, 1f),
                    in rect,
                    CarbonUiPalette.TextPrimary,
                    black,
                    1f);
            }

            RectangleF controlsRect = GetControlsButtonRect(ox, oy);
            CarbonUiSkin.DrawCenteredText(
                spriteBatch,
                font,
                CarbonUiSkin.TruncateToWidth(font, GameText.Get("settings.controls_btn"), controlsRect.Width - 16f, 1f),
                in controlsRect,
                CarbonUiPalette.TextPrimary,
                black,
                1f);
        }
        else
        {
            spriteBatch.DrawOutlinedString(font, GameText.Get("settings.section.combat"), new Vector2(ox + 36f, oy + 68f), CarbonUiPalette.TextWarm, black, 1, 1f);
            spriteBatch.DrawOutlinedString(font, GameText.Get("settings.section.menus"), new Vector2(ox + 292f, oy + 68f), CarbonUiPalette.TextWarm, black, 1, 1f);

            for (int i = 0; i < s_controlsLeft.Length; i++)
            {
                float y = oy + 96f + (i * 32f);
                spriteBatch.DrawOutlinedString(font, GameText.Get(s_controlsLeft[i].KeyLabel), new Vector2(ox + 36f, y), CarbonUiPalette.TextWarm, black, 1, 1f);
                spriteBatch.DrawOutlinedString(font, GameText.Get(s_controlsLeft[i].ActionLabel), new Vector2(ox + 146f, y), CarbonUiPalette.TextPrimary, black, 1, 1f);
            }

            for (int i = 0; i < s_controlsRight.Length; i++)
            {
                float y = oy + 96f + (i * 32f);
                spriteBatch.DrawOutlinedString(font, GameText.Get(s_controlsRight[i].KeyLabel), new Vector2(ox + 292f, y), CarbonUiPalette.TextWarm, black, 1, 1f);
                spriteBatch.DrawOutlinedString(font, GameText.Get(s_controlsRight[i].ActionLabel), new Vector2(ox + 388f, y), CarbonUiPalette.TextPrimary, black, 1, 1f);
            }
        }

        CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("settings.done"), GetDoneButtonRect(ox, oy), CarbonUiPalette.TextPrimary, black, 1f);
    }

    /// <summary>Gets an option button rectangle in row <paramref name="row"/> (<c>0..3</c>), col <paramref name="col"/> (<c>0..1</c>).</summary>
    internal static RectangleF GetOptionButtonRect(float ox, float oy, int row, int col) =>
        new(ox + 20f + (col * 268f), oy + 58f + (row * 48f), 252f, 38f);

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

    /// <summary>Gets the localization key for UI scale <paramref name="choice"/>.</summary>
    internal static string UiScaleLabelKey(float? choice) => choice switch
    {
        null => "settings.ui_scale.auto",
        <= 1.05f => "settings.ui_scale.x1",
        <= 1.3f => "settings.ui_scale.x1_25",
        <= 1.6f => "settings.ui_scale.x1_5",
        _ => "settings.ui_scale.x2",
    };

    private (float Ox, float Oy, float Width, float Height) ComputeFrame(int viewportWidth, int viewportHeight)
    {
        float w = _page == SettingsPage.Menu ? MenuPanelW : SubPanelW;
        float h = _page == SettingsPage.Menu ? MenuPanelH : SubPanelH;
        return (MathF.Floor((viewportWidth - w) * 0.5f), MathF.Floor((viewportHeight - h) * 0.5f), w, h);
    }

    private static RectangleF GetMenuButtonRect(float ox, float oy, int index) =>
        new(ox + 40f, oy + 66f + (index * 56f), 360f, 44f);

    private static RectangleF GetControlsButtonRect(float ox, float oy) =>
        new(ox + 20f, oy + 258f, SubPanelW - 40f, 38f);

    private static RectangleF GetDoneButtonRect(float ox, float oy) =>
        new(ox + MathF.Floor((SubPanelW - 240f) * 0.5f), oy + 344f, 240f, 40f);

    private static string FormatOptionText(int idx, UiSettings settings)
    {
        (string labelKey, string valueText) = idx switch
        {
            0 => ("settings.show_minimap", GameText.Get(settings.ShowMinimap ? "settings.on" : "settings.off")),
            1 => ("settings.show_combat_numbers", GameText.Get(settings.ShowCombatNumbers ? "settings.on" : "settings.off")),
            2 => ("combat_feel.screen_shake", GameText.Get(settings.ScreenShake ? "settings.on" : "settings.off")),
            3 => ("combat_feel.reduce_flashes", GameText.Get(settings.ReduceFlashes ? "settings.on" : "settings.off")),
            4 => ("settings.camera_zoom", GameText.Get(s_zoomLabels[Math.Clamp(settings.CameraZoomPreset, 0, s_zoomLabels.Length - 1)])),
            5 => ("settings.graphics_quality", GameText.Get(s_qualityLabels[Math.Clamp((int)settings.EffectiveGraphicsQuality, 0, s_qualityLabels.Length - 1)])),
            6 => ("settings.ui_scale", GameText.Get(UiScaleLabelKey(settings.UiScaleChoice))),
            _ => ("settings.language", GameText.Current.Locale.NativeName),
        };
        return GameText.Format("settings.option_pair", new TextArg("label", GameText.Get(labelKey)), new TextArg("value", valueText));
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
