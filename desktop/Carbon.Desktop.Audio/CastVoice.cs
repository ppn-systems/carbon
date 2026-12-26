// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;

namespace Carbon.Desktop.Audio;

/// <summary>
/// The sounds of a cast, heard when they are seen: the float landing, the bite, the fish breaking out and the line
/// snapping (ADR-083). A nibble has none. Allocation-free.
/// </summary>
internal sealed class CastVoice
{
    // Seconds until the float is seen to land and the fish to break out; negative when nothing is waited for.
    private float _landsIn = -1f;
    private float _breaksIn = -1f;

    /// <summary>Plays what this frame brings.</summary>
    /// <param name="audio">Audio service.</param>
    /// <param name="frame">This frame's world state.</param>
    /// <param name="before">The phase of the cast a frame ago.</param>
    /// <param name="dt">Frame seconds.</param>
    public void Update(GameAudio audio, in WorldSoundFrame frame, FishingPhase before, float dt)
    {
        FishingPhase now = frame.Fishing.Phase;
        if (now == FishingPhase.Bite && before != FishingPhase.Bite)
        {
            audio.PlayAt(AudioCueIds.Splash, frame.FloatPosition);
        }

        if (now == FishingPhase.Missed && before == FishingPhase.Bite)
        {
            audio.PlayAt(AudioCueIds.FishingSnap, frame.PlayerPosition);
        }

        Await(audio, ref _landsIn, now == FishingPhase.Waiting, before != now, frame.FloatLandsAfter, dt, AudioCueIds.FishingLand, frame.FloatPosition);
        Await(audio, ref _breaksIn, now == FishingPhase.Caught, before != now, frame.FishBreaksAfter, dt, AudioCueIds.FishingLift, frame.FloatPosition);
    }

    // Plays a cue at its place so many seconds after its phase began, unless the phase ends first.
    private static void Await(GameAudio audio, ref float left, bool holds, bool began, float after, float dt, string cue, Vector2 at)
    {
        if (!holds)
        {
            left = -1f;
            return;
        }

        left = began ? after : left > 0f ? MathF.Max(0f, left - dt) : left;
        if (left == 0f)
        {
            audio.PlayAt(cue, at);
            left = -1f;
        }
    }
}
