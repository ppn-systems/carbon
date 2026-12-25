// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>The rows of the Music &amp; Sounds page, in grid order: the sliders first.</summary>
internal static class SettingsAudioRows
{
    // OpenAL Soft puts its own name before each device's; the row has no room for it and it says nothing to a player.
    private const string DevicePrefix = "OpenAL Soft on ";

    public static SettingRow[] Create(UiSettingsStore store, Func<IReadOnlyList<string>> devices)
    {
        AudioSettings audio = store.Settings.Audio;
        SettingRow Switch(string labelKey, Func<bool> isOn, Action toggle) => SettingRow.Switch(labelKey, isOn, () => Change(toggle));
        void Change(Action change)
        {
            change();
            store.Take(audio);
        }

        static bool Set(int before, Action set, Func<int> after)
        {
            set();
            return after() != before;
        }

        string shownDevice = string.Empty;
        string shownName = string.Empty;
        string DeviceName()
        {
            if (audio.AudioDevice.Length == 0)
            {
                return GameText.Get("settings.audio.device_default");
            }

            // Kept until the device changes, so a drawn frame does not cut it anew.
            if (!ReferenceEquals(shownDevice, audio.AudioDevice))
            {
                shownDevice = audio.AudioDevice;
                shownName = ReadableDeviceName(shownDevice);
            }

            return shownName;
        }

        return
        [
            SettingRow.Volume("settings.audio.master", () => audio.MasterVolume,
                v => Set(audio.MasterVolume, () => audio.MasterVolume = v, () => audio.MasterVolume)),
            SettingRow.Volume("settings.audio.music_volume", () => audio.MusicVolume,
                v => Set(audio.MusicVolume, () => audio.MusicVolume = v, () => audio.MusicVolume)),
            SettingRow.Volume("settings.audio.sfx", () => audio.SfxVolume,
                v => Set(audio.SfxVolume, () => audio.SfxVolume = v, () => audio.SfxVolume)),
            SettingRow.Volume("settings.audio.ambience", () => audio.AmbienceVolume,
                v => Set(audio.AmbienceVolume, () => audio.AmbienceVolume = v, () => audio.AmbienceVolume)),
            SettingRow.Volume("settings.audio.ui", () => audio.UiVolume,
                v => Set(audio.UiVolume, () => audio.UiVolume = v, () => audio.UiVolume)),
            Switch("settings.audio.music", () => audio.MusicEnabled, () => audio.MusicEnabled = !audio.MusicEnabled),
            Switch("settings.audio.mute_all", () => audio.MuteAll, () => audio.MuteAll = !audio.MuteAll),
            Switch("settings.audio.mute_unfocused", () => audio.MuteWhenUnfocused, () => audio.MuteWhenUnfocused = !audio.MuteWhenUnfocused),
            Switch("settings.audio.combat_music", () => audio.CombatMusic, () => audio.CombatMusic = !audio.CombatMusic),
            SettingRow.Choice("settings.audio.device", DeviceName, () => Change(() => audio.CycleDevice(devices()))),
        ];
    }

    /// <summary>The name of <paramref name="device"/> as a player reads it.</summary>
    internal static string ReadableDeviceName(string device) =>
        device.StartsWith(DevicePrefix, StringComparison.Ordinal) ? device[DevicePrefix.Length..] : device;
}
