// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Controls tab page of <see cref="SettingsModalWidget"/>: one keycap + action row per <see cref="GameAction"/>; a click
/// on a row waits for its new key (<see cref="KeyCapture"/>).
/// </summary>
internal sealed class SettingsControlsPage
{
    private static readonly string[] s_sectionKeys =
    [
        "settings.section.acting", "settings.section.windows", "settings.section.hotbar", "settings.section.skills",
    ];

    // One entry per GameAction, in order. Written out so the locale guard sees every key in use.
    private static readonly string[] s_labelKeys =
    [
        "settings.action.move_up", "settings.action.move_down", "settings.action.move_left", "settings.action.move_right",
        "settings.action.sprint", "settings.action.jump", "settings.action.attack", "settings.action.lock_target",
        "settings.action.interact", "settings.action.harvest", "settings.action.door", "settings.action.drop",
        "settings.action.rest", "settings.action.chat", "settings.action.ping", "settings.action.inventory", "settings.action.craft",
        "settings.action.forge", "settings.action.repair", "settings.action.build", "settings.action.rotate",
        "settings.action.demolish", "settings.action.social", "settings.action.map", "settings.action.codex",
        "settings.action.quests", "settings.action.pets", "settings.action.hide_hud", "settings.action.screenshot", "settings.action.fullscreen",
        "settings.action.hotbar", "settings.action.hotbar", "settings.action.hotbar",
        "settings.action.hotbar", "settings.action.hotbar", "settings.action.hotbar",
        "settings.action.hotbar", "settings.action.hotbar", "settings.action.hotbar",
        "settings.action.skill_slot", "settings.action.skill_slot", "settings.action.skill_slot",
        "settings.action.skill_slot", "settings.action.skill_slot", "settings.action.skill_slot",
        "settings.action.skill_slot", "settings.action.skill_slot", "settings.action.skill_slot",
    ];

    private readonly CachedText[] _numbered = CachedText.CreateArray(KeyBindings.ActionCount);
    private readonly CachedText _status = new();

    // A long key name widens its cap; measured by the text pass, read by the skin pass of the next frame.
    private readonly float[] _capWidths = new float[KeyBindings.ActionCount];

    /// <summary>Gets the localized name of <paramref name="action"/> as its row shows it.</summary>
    internal string Label(GameAction action)
    {
        int slot = action is >= GameAction.Hotbar1 and <= GameAction.Hotbar9
            ? action - GameAction.Hotbar1 + 1
            : action >= GameAction.Skill1 ? action - GameAction.Skill1 + 1 : 0;
        return slot == 0
            ? GameText.Get(s_labelKeys[(int)action])
            : _numbered[(int)action].Format(s_labelKeys[(int)action], new TextArg("slot", slot));
    }

    /// <summary>Gets the cap of <paramref name="action"/> as wide as the key name last drawn in it.</summary>
    internal RectangleF CapRect(float ox, float oy, GameAction action)
    {
        RectangleF cap = GetControlCapRect(ox, oy, action);
        return new RectangleF(cap.X, cap.Y, MathF.Max(cap.Width, _capWidths[(int)action]), cap.Height);
    }

    internal void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, KeyCapture capture, float ox, float oy, Vector2? mouse)
    {
        UiSurface.DrawCard(spriteBatch, skin, new RectangleF(ox + UiMetrics.WindowInset, oy + UiMetrics.WindowContentTop, ControlsPanelW - (2f * UiMetrics.WindowInset), ControlsCardHeight));
        for (int i = 0; i < KeyBindings.ActionCount; i++)
        {
            GameAction action = (GameAction)i;
            RectangleF row = GetControlRowRect(ox, oy, action);
            RectangleF cap = this.CapRect(ox, oy, action);
            bool marked = capture.Action == action || (capture.Swapped is { } swapped && (swapped == action || capture.Rebound == action));
            bool hover = mouse is { } point && row.Contains(point);
            UiRow.Draw(spriteBatch, skin, in row, hover, marked);
            UiKeyCap.Draw(spriteBatch, skin, in cap);
        }

        RectangleF reset = GetControlsResetRect(ox, oy);
        UiButton.Draw(spriteBatch, skin, in reset, UiButtonKind.Secondary, UiButton.Resolve(in reset, mouse, pointerDown: false));
    }

    internal void DrawText(SpriteBatch spriteBatch, BitmapFont font, KeyCapture capture, KeyBindings keys, float ox, float oy, ColorRgba outline)
    {
        // Hints and rows name keys from one table; the call is free while it has not changed.
        GameText.UseKeys(keys);
        for (int column = 0; column < s_sectionKeys.Length; column++)
        {
            RectangleF first = GetControlRowRect(ox, oy, FirstInColumn(column));
            spriteBatch.DrawOutlinedString(font, GameText.Get(s_sectionKeys[column]), new Vector2(first.X, oy + 62f), UiPalette.TextWarm, outline, 1, UiMetrics.BodyScale);
        }

        Span<char> scratch = stackalloc char[256];
        for (int i = 0; i < KeyBindings.ActionCount; i++)
        {
            GameAction action = (GameAction)i;
            RectangleF row = GetControlRowRect(ox, oy, action);
            string key = capture.Action == action ? "..." : GameText.KeyName(action);
            _capWidths[i] = UiKeyCap.Measure(font, key);
            RectangleF cap = this.CapRect(ox, oy, action);
            UiKeyCap.DrawText(spriteBatch, font, key, in cap);

            float actionX = cap.Right + 8f;
            ReadOnlySpan<char> label = NineSliceUiSkin.TruncateToWidth(font, this.Label(action).AsSpan(), row.Right - actionX - 4f, scratch, out TextMeasureOutcome measure, UiMetrics.BodyScale);
            spriteBatch.DrawOutlinedString(font, label, new Vector2(actionX, row.Y + MathF.Floor((row.Height - measure.Height) * 0.5f)), UiPalette.TextPrimary, outline, 1, UiMetrics.BodyScale);
        }

        string status = capture.Action is { } waiting
            ? _status.Format("settings.controls.waiting", new TextArg("action", this.Label(waiting)))
            : capture.Swapped is { } other
                ? _status.Format("settings.controls.swapped", new TextArg("action", this.Label(capture.Rebound)), new TextArg("other", this.Label(other)))
                : GameText.Get("settings.controls.hint");
        RectangleF line = new(ox + 20f, oy + 460f, ControlsPanelW - 40f, 22f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, status, in line, UiPalette.TextWarm, outline, 0.9f);

        RectangleF reset = GetControlsResetRect(ox, oy);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("settings.controls.reset"), in reset, UiPalette.TextPrimary, outline, 1f);
    }
}
