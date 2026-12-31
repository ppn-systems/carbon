// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.ObjectModel;
using Carbon.Graphics.Audio.Mixing;

namespace Carbon.Graphics.Audio.Catalog;

/// <summary>
/// One data-driven sound cue from <c>resources/audio/audio.json</c> (ADR-057): which files to pick from, which bus,
/// how much random pitch/volume variation, how many may overlap and how often it may retrigger.
/// </summary>
public sealed class AudioCue
{
    /// <summary>Gets the lower_snake cue id the game plays it by.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the variation files (relative to the audio root); one is picked at random per play.</summary>
    public required ReadOnlyCollection<string> Files { get; init; }

    /// <summary>Gets the mixer bus.</summary>
    public AudioBus Bus { get; init; } = AudioBus.Sfx;

    /// <summary>Gets the base linear volume (<c>0..1</c>).</summary>
    public float Volume { get; init; } = 1f;

    /// <summary>Gets the lowest random pitch multiplier.</summary>
    public float PitchMin { get; init; } = 1f;

    /// <summary>Gets the highest random pitch multiplier.</summary>
    public float PitchMax { get; init; } = 1f;

    /// <summary>Gets the random volume reduction range (<c>0..1</c>): each play is scaled by <c>1 - rand × jitter</c>.</summary>
    public float VolumeJitter { get; init; }

    /// <summary>Gets the maximum simultaneous voices of this cue (the oldest is replaced beyond it).</summary>
    public int MaxInstances { get; init; } = 4;

    /// <summary>Gets the minimum seconds between two starts of this cue (anti-spam).</summary>
    public float CooldownSeconds { get; init; }

    /// <summary>Gets the voice priority (higher survives eviction when the pool is full).</summary>
    public int Priority { get; init; } = 50;

    /// <summary>Gets a value indicating whether the cue loops until stopped.</summary>
    public bool Loop { get; init; }

    /// <summary>Gets a value indicating whether the cue is panned and attenuated relative to the listener.</summary>
    public bool Spatial { get; init; }

    /// <summary>Gets the world distance (pixels) beyond which a spatial cue is culled.</summary>
    public float MaxDistance { get; init; } = 720f;

    /// <summary>
    /// Gets how far music and ambience dip while this cue plays, in dB (0 = no ducking, otherwise negative). The dip
    /// lasts while a voice of the cue plays.
    /// </summary>
    public float DuckDecibels { get; init; }

    /// <summary>Gets a value indicating whether the file is streamed (music / ambience beds) instead of decoded up front.</summary>
    public bool Stream { get; init; }

    /// <summary>Gets the dense index assigned by <see cref="AudioCatalog"/>.</summary>
    public int Index { get; internal set; }

    /// <summary>Parses a lower-case bus name (<c>master</c>, <c>music</c>, <c>sfx</c>, <c>ambience</c>, <c>ui</c>).</summary>
    /// <param name="value">Bus name.</param>
    /// <param name="bus">Parsed bus.</param>
    /// <returns><see langword="true"/> when the name is a known bus.</returns>
    public static bool TryParseBus(string? value, out AudioBus bus)
    {
        switch (value)
        {
            case "master":
                bus = AudioBus.Master;
                return true;
            case "music":
                bus = AudioBus.Music;
                return true;
            case "sfx":
                bus = AudioBus.Sfx;
                return true;
            case "ambience":
                bus = AudioBus.Ambience;
                return true;
            case "ui":
                bus = AudioBus.Ui;
                return true;
            default:
                bus = AudioBus.Sfx;
                return false;
        }
    }

    /// <summary>Gets the random pitch for a unit random value <paramref name="unit"/> in <c>0..1</c>.</summary>
    /// <param name="unit">Random value.</param>
    /// <returns>Pitch multiplier.</returns>
    public float PitchAt(float unit) => this.PitchMin + ((this.PitchMax - this.PitchMin) * Math.Clamp(unit, 0f, 1f));

    /// <summary>Gets the random volume for a unit random value <paramref name="unit"/> in <c>0..1</c>.</summary>
    /// <param name="unit">Random value.</param>
    /// <returns>Linear volume.</returns>
    public float VolumeAt(float unit) => this.Volume * (1f - (this.VolumeJitter * Math.Clamp(unit, 0f, 1f)));

    internal AudioCue Clone() =>
        new()
        {
            Id = this.Id,
            Files = this.Files,
            Bus = this.Bus,
            Volume = this.Volume,
            PitchMin = this.PitchMin,
            PitchMax = this.PitchMax,
            VolumeJitter = this.VolumeJitter,
            MaxInstances = this.MaxInstances,
            CooldownSeconds = this.CooldownSeconds,
            Priority = this.Priority,
            Loop = this.Loop,
            Spatial = this.Spatial,
            MaxDistance = this.MaxDistance,
            DuckDecibels = this.DuckDecibels,
            Stream = this.Stream,
        };
}
