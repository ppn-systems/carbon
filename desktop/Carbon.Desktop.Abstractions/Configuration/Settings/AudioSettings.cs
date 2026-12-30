// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration.Profiles;

namespace Carbon.Desktop.Abstractions.Configuration.Settings;

/// <summary>The sound: volumes, switches and the output device (ADR-057).</summary>
public sealed class AudioSettings : IPlayerFileGroup
{
    /// <summary>The loudest a volume goes; the quietest is 0.</summary>
    public const int MaxVolume = 100;

    /// <summary>How far one press of an arrow key, or one notch of a slider, moves a volume.</summary>
    public const int VolumeStep = 5;

    private int _master = 100;
    private int _music = 70;
    private int _effects = 80;
    private int _ambience = 70;
    private int _interface = 70;
    private string _device = string.Empty;

    /// <summary>Gets or sets the master volume (<c>0..100</c>).</summary>
    public int MasterVolume
    {
        get => _master;
        set => _master = Clamp(value);
    }

    /// <summary>Gets or sets the music volume (<c>0..100</c>).</summary>
    public int MusicVolume
    {
        get => _music;
        set => _music = Clamp(value);
    }

    /// <summary>Gets or sets the sound effects volume (<c>0..100</c>).</summary>
    public int SfxVolume
    {
        get => _effects;
        set => _effects = Clamp(value);
    }

    /// <summary>Gets or sets the ambience volume (<c>0..100</c>).</summary>
    public int AmbienceVolume
    {
        get => _ambience;
        set => _ambience = Clamp(value);
    }

    /// <summary>Gets or sets the interface sounds volume (<c>0..100</c>).</summary>
    public int UiVolume
    {
        get => _interface;
        set => _interface = Clamp(value);
    }

    /// <summary>Gets or sets whether music plays at all.</summary>
    public bool MusicEnabled { get; set; } = true;

    /// <summary>Gets or sets whether every sound is muted.</summary>
    public bool MuteAll { get; set; }

    /// <summary>Gets or sets whether the game goes silent while its window is unfocused (on by default).</summary>
    public bool MuteWhenUnfocused { get; set; } = true;

    /// <summary>Gets or sets whether combat and boss music replace exploration music during fights.</summary>
    public bool CombatMusic { get; set; } = true;

    /// <summary>Gets or sets the audio output device name (empty = system default).</summary>
    public string AudioDevice
    {
        get => _device;
        set => _device = value?.Trim() ?? string.Empty;
    }

    /// <inheritdoc/>
    public string Prefix => "audio";

    /// <summary>Takes the device after the current one of <paramref name="devices"/>, the system default after the last.</summary>
    public void CycleDevice(IReadOnlyList<string> devices)
    {
        ArgumentNullException.ThrowIfNull(devices);
        int next = 0;
        if (this.AudioDevice.Length > 0)
        {
            next = devices.Count;
            for (int i = 0; i < devices.Count; i++)
            {
                if (string.Equals(devices[i], this.AudioDevice, StringComparison.Ordinal))
                {
                    next = i + 1;
                    break;
                }
            }
        }

        this.AudioDevice = next < devices.Count ? devices[next] : string.Empty;
    }

    /// <inheritdoc/>
    public bool TryRead(string name, string value)
    {
        bool isBool = bool.TryParse(value, out bool flag);
        bool isNumber = SettingText.TryRead(value, out int volume);
        switch (name)
        {
            case "master_volume" when isNumber:
                this.MasterVolume = volume;
                return true;
            case "music_volume" when isNumber:
                this.MusicVolume = volume;
                return true;
            case "sfx_volume" when isNumber:
                this.SfxVolume = volume;
                return true;
            case "ambience_volume" when isNumber:
                this.AmbienceVolume = volume;
                return true;
            case "ui_volume" when isNumber:
                this.UiVolume = volume;
                return true;
            case "music" when isBool:
                this.MusicEnabled = flag;
                return true;
            case "mute_all" when isBool:
                this.MuteAll = flag;
                return true;
            case "mute_when_unfocused" when isBool:
                this.MuteWhenUnfocused = flag;
                return true;
            case "combat_music" when isBool:
                this.CombatMusic = flag;
                return true;
            case "device":
                this.AudioDevice = value;
                return true;
            default:
                return false;
        }
    }

    /// <inheritdoc/>
    public IEnumerable<(string Name, string Value)> Entries() =>
    [
        ("master_volume", SettingText.Of(this.MasterVolume)),
        ("music_volume", SettingText.Of(this.MusicVolume)),
        ("sfx_volume", SettingText.Of(this.SfxVolume)),
        ("ambience_volume", SettingText.Of(this.AmbienceVolume)),
        ("ui_volume", SettingText.Of(this.UiVolume)),
        ("music", SettingText.Of(this.MusicEnabled)),
        ("mute_all", SettingText.Of(this.MuteAll)),
        ("mute_when_unfocused", SettingText.Of(this.MuteWhenUnfocused)),
        ("combat_music", SettingText.Of(this.CombatMusic)),
        ("device", this.AudioDevice),
    ];

    private static int Clamp(int volume) => Math.Clamp(volume, 0, MaxVolume);
}
