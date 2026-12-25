// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Audio &amp; Sounds tab page of <see cref="SettingsModalWidget"/>: volume sliders, mute toggles, and device selector.
/// </summary>
internal static class SettingsAudioPage
{
    internal const int AudioOptionCount = 10;
    internal const int AudioSliderCount = 5;
    private const float SliderPadX = 14f;

    internal static int HitSlider(Vector2 mousePos, float ox, float oy)
    {
        for (int idx = 0; idx < AudioSliderCount; idx++)
        {
            if (GetOptionButtonRect(ox, oy, idx / 2, idx % 2).Contains(mousePos))
            {
                return idx;
            }
        }

        return -1;
    }

    internal static bool UpdateSlider(int sliderIndex, Vector2 mousePos, UiSettings settings, float ox, float oy)
    {
        if (sliderIndex is < 0 or >= AudioSliderCount)
        {
            return false;
        }

        RectangleF rect = GetOptionButtonRect(ox, oy, sliderIndex / 2, sliderIndex % 2);
        int next = SliderValueAt(in rect, mousePos.X);
        if (GetSliderValue(sliderIndex, settings) == next)
        {
            return false;
        }

        SetSliderValue(sliderIndex, settings, next);
        return true;
    }

    /// <summary>Moves a volume slider by <paramref name="step"/> notches of 5 percent; returns whether it changed.</summary>
    internal static bool StepSlider(int sliderIndex, int step, UiSettings settings)
    {
        if (sliderIndex is < 0 or >= AudioSliderCount)
        {
            return false;
        }

        int current = GetSliderValue(sliderIndex, settings);
        int next = Math.Clamp(current + (step * 5), 0, 100);
        if (next == current)
        {
            return false;
        }

        SetSliderValue(sliderIndex, settings, next);
        return true;
    }

    internal static SettingsModalAction HandleClick(
        Vector2 mousePos,
        UiSettings settings,
        float ox,
        float oy,
        IReadOnlyList<string> audioDevices)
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
                    settings.AudioDevice = NextAudioDevice(settings.AudioDevice, audioDevices);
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
        Vector2? mouseScreenPos)
    {
        for (int idx = 0; idx < AudioOptionCount; idx++)
        {
            RectangleF rect = GetOptionButtonRect(ox, oy, idx / 2, idx % 2);
            bool hover = mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value);
            UiRow.Draw(spriteBatch, skin, in rect, hover);
            if (TryGetToggle(idx, settings, out bool on))
            {
                SettingsOptionRow.DrawSwitch(spriteBatch, skin, in rect, on, hover);
            }
            else if (idx < AudioSliderCount)
            {
                RectangleF track = new(rect.X + SliderPadX, rect.Bottom - 8f, rect.Width - (2f * SliderPadX), UiGauge.Thin);
                UiGauge.Draw(spriteBatch, skin, in track, GetSliderValue(idx, settings) / 100f, UiPalette.Ember);
            }
        }
    }

    internal static void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        UiSettings settings,
        float ox,
        float oy,
        ColorRgba outline)
    {
        for (int idx = 0; idx < AudioOptionCount; idx++)
        {
            RectangleF rect = GetOptionButtonRect(ox, oy, idx / 2, idx % 2);
            ReadOnlySpan<char> value = idx < AudioSliderCount
                ? SettingsOptionLabels.PercentText[Math.Clamp(GetSliderValue(idx, settings), 0, 100)]
                : TryGetToggle(idx, settings, out _)
                    ? default
                    : string.IsNullOrEmpty(settings.AudioDevice) ? GameText.Get("settings.audio.device_default") : ReadableDeviceName(settings.AudioDevice);
            float lift = idx < AudioSliderCount ? 4f : 0f;
            SettingsOptionRow.DrawText(spriteBatch, font, in rect, GameText.Get(AudioLabelKey(idx)), value, outline, lift: lift);
        }
    }

    internal static int SliderValueAt(in RectangleF row, float mouseX)
    {
        float t = (mouseX - (row.X + SliderPadX)) / MathF.Max(1f, row.Width - (2f * SliderPadX));
        return Math.Clamp((int)MathF.Round(Math.Clamp(t, 0f, 1f) * 20f) * 5, 0, 100);
    }

    // OpenAL Soft puts its own name before each device's; the row has no room for it and it says nothing to a player.
    internal static ReadOnlySpan<char> ReadableDeviceName(string device) =>
        device.StartsWith("OpenAL Soft on ", StringComparison.Ordinal)
            ? device.AsSpan(device.IndexOf(" on ", StringComparison.Ordinal) + 4)
            : device;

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

    private static bool TryGetToggle(int idx, UiSettings settings, out bool on)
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
}
