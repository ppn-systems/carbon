// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings.Pages;

/// <summary>
/// The two rows of a singleplayer world under the display rows: allow cheats, asked once, and the game mode (ADR-078).
/// What they change is the world's, so the scene does it.
/// </summary>
internal sealed class SettingsWorldRows(Func<SettingsModalContext> context)
{
    public SettingsConfirmDialog Dialog { get; } = new(
        new SettingsQuestionKeys(
            "settings.cheats_confirm_title", "settings.cheats_confirm_body", "settings.cheats_confirm_accept", "settings.cheats_confirm_cancel"),
        SettingsModalAction.ToggleLocalCheats);

    public bool TryClick(Vector2 point, float ox, float oy, out SettingsModalAction action)
    {
        SettingsModalContext now = context();
        if (GetLocalCheatsButtonRect(ox, oy).Contains(point))
        {
            if (now.CheatsNever)
            {
                action = SettingsModalAction.OneLifeCheatsAttempt;
                return true;
            }

            action = SettingsModalAction.ToggleLocalCheats;
            if (!now.LocalCheatsEnabled && !now.LocalCheatsUsed)
            {
                this.Dialog.Open();
                action = SettingsModalAction.SettingChanged;
            }

            return true;
        }

        action = now.LocalCheatsEnabled ? SettingsModalAction.ToggleLocalGameMode : SettingsModalAction.LockedGameModeAttempt;
        return GetLocalGameModeButtonRect(ox, oy).Contains(point);
    }

    public void DrawSkin(in SettingsSkinPass pass, float ox, float oy)
    {
        RectangleF cheats = GetLocalCheatsButtonRect(ox, oy);
        bool cheatsHover = !context().CheatsNever && pass.Mouse is { } overCheats && cheats.Contains(overCheats);
        UiRow.Draw(pass.SpriteBatch, pass.Skin, in cheats, cheatsHover);
        SettingsOptionRow.DrawSwitch(pass.SpriteBatch, pass.Skin, in cheats, context().LocalCheatsEnabled, cheatsHover);

        // Locked until cheats are on: no hover, and its words are muted.
        RectangleF mode = GetLocalGameModeButtonRect(ox, oy);
        bool modeHover = context().LocalCheatsEnabled && pass.Mouse is { } overMode && mode.Contains(overMode);
        UiRow.Draw(pass.SpriteBatch, pass.Skin, in mode, modeHover);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, float ox, float oy)
    {
        SettingsModalContext now = context();
        RectangleF cheats = GetLocalCheatsButtonRect(ox, oy);
        SettingsOptionRow.DrawText(
            spriteBatch, font, in cheats, GameText.Get("singleplayer.field.allow_cheats"), default, UiPalette.TextOutline,
            locked: now.CheatsNever);

        RectangleF mode = GetLocalGameModeButtonRect(ox, oy);
        SettingsOptionRow.DrawText(
            spriteBatch,
            font,
            in mode,
            GameText.Get("settings.game_mode"),
            GameText.Get(now.ActiveGameMode == GameMode.Creative ? "gamemode.creative" : "gamemode.survival"),
            UiPalette.TextOutline,
            locked: !now.LocalCheatsEnabled);
    }
}
