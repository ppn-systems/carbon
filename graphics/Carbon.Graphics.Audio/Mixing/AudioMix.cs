// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Audio.Mixing;

/// <summary>
/// Bus volumes and mute switches (ADR-057). Effective gain of a bus is <c>master × bus</c>, zero when muted. Gains are
/// cached on every change so reading them per voice per frame is a table lookup.
/// </summary>
public sealed class AudioMix
{
    private const int BusCount = 5;

    private readonly int[] _percent = [100, 70, 80, 70, 70];
    private readonly float[] _gain = new float[BusCount];
    private bool _muteAll;
    private bool _musicEnabled = true;
    private bool _muteWhenUnfocused = true;
    private bool _windowFocused = true;

    /// <summary>Initializes a new instance of the <see cref="AudioMix"/> class with default volumes.</summary>
    public AudioMix() => this.Recompute();

    /// <summary>Gets or sets a value indicating whether everything is silent.</summary>
    public bool MuteAll
    {
        get => _muteAll;
        set
        {
            _muteAll = value;
            this.Recompute();
        }
    }

    /// <summary>Gets or sets a value indicating whether the music bus plays at all.</summary>
    public bool MusicEnabled
    {
        get => _musicEnabled;
        set
        {
            _musicEnabled = value;
            this.Recompute();
        }
    }

    /// <summary>Gets or sets a value indicating whether losing window focus silences the game.</summary>
    public bool MuteWhenUnfocused
    {
        get => _muteWhenUnfocused;
        set
        {
            _muteWhenUnfocused = value;
            this.Recompute();
        }
    }

    /// <summary>Gets or sets a value indicating whether the game window has input focus.</summary>
    public bool WindowFocused
    {
        get => _windowFocused;
        set
        {
            _windowFocused = value;
            this.Recompute();
        }
    }

    /// <summary>Gets the slider value (<c>0..100</c>) of <paramref name="bus"/>.</summary>
    /// <param name="bus">Mixer bus.</param>
    /// <returns>Slider percentage.</returns>
    public int GetVolumePercent(AudioBus bus) => _percent[Index(bus)];

    /// <summary>Sets the slider value of <paramref name="bus"/> (clamped to <c>0..100</c>).</summary>
    /// <param name="bus">Mixer bus.</param>
    /// <param name="percent">Slider percentage.</param>
    public void SetVolumePercent(AudioBus bus, int percent)
    {
        _percent[Index(bus)] = Math.Clamp(percent, 0, 100);
        this.Recompute();
    }

    /// <summary>Gets the effective linear gain of <paramref name="bus"/> (master included; zero when muted).</summary>
    /// <param name="bus">Mixer bus.</param>
    /// <returns>Linear gain in <c>0..1</c>.</returns>
    public float GetGain(AudioBus bus) => _gain[Index(bus)];

    private static int Index(AudioBus bus) => (int)bus is >= 0 and < BusCount ? (int)bus : (int)AudioBus.Sfx;

    private void Recompute()
    {
        bool silent = _muteAll || (_muteWhenUnfocused && !_windowFocused);
        float master = silent ? 0f : VolumeMath.SliderToGain(_percent[0]);
        _gain[0] = master;
        for (int i = 1; i < BusCount; i++)
        {
            _gain[i] = master * VolumeMath.SliderToGain(_percent[i]);
        }

        if (!_musicEnabled)
        {
            _gain[(int)AudioBus.Music] = 0f;
        }
    }
}
