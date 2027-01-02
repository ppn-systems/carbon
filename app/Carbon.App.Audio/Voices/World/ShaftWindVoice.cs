// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Audio.Playback;

namespace Carbon.App.Audio.Voices.World;

/// <summary>
/// The wind of the deep shaft of a mine (ADR-227 D1): heard from where the shaft is, louder as one comes nearer and
/// panned to it. Allocation-free.
/// </summary>
internal sealed class ShaftWindVoice(GameAudio audio)
{
    // As the cue's maxDistance: farther off nothing is kept running.
    private const float Earshot = 640f;

    private readonly SoundLoop _wind = new(AudioCueIds.MineShaftWind);

    /// <summary>Sounds the wind for a frame; <paramref name="shaft"/> is <see langword="null"/> outside a mine.</summary>
    public void Update(Vector2? shaft, Vector2 listener) => audio.Keep(
        _wind,
        shaft is { } at && Vector2.DistanceSquared(at, listener) < Earshot * Earshot,
        shaft.GetValueOrDefault());
}
