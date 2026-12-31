// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Audio.Environment;
using Carbon.Desktop.Audio.Playback;

namespace Carbon.Desktop.Audio.Voices.Combat;

/// <summary>
/// The sounds of a cast, heard when they are seen: the float landing, the bite, the reel and the slipping line of a
/// contest (ADR-208), the fish breaking out and the line snapping (ADR-083). A nibble has none. Allocation-free.
/// </summary>
internal sealed class CastVoice
{
    // Seconds until the float is seen to land and the fish to break out; negative when nothing is waited for.
    private float _landsIn = -1f;
    private float _breaksIn = -1f;
    private float _reelIn;
    private bool _slipped;

    // Seconds between two clicks of the reel.
    private const float ReelEvery = 0.16f;

    /// <summary>Plays what this frame brings.</summary>
    /// <param name="audio">Audio service.</param>
    /// <param name="line">The line this frame.</param>
    /// <param name="before">The phase of the cast a frame ago.</param>
    /// <param name="hero">Where the hero stands.</param>
    /// <param name="dt">Frame seconds.</param>
    public void Update(GameAudio audio, in WaterLine line, FishingPhase before, Vector2 hero, float dt)
    {
        FishingPhase now = line.View.Phase;
        if (now == FishingPhase.Bite && before != FishingPhase.Bite)
        {
            audio.PlayAt(AudioCueIds.Splash, line.Bobber);
        }

        if (now == FishingPhase.Fighting)
        {
            this.Fight(audio, line.Slipping, hero, dt);
        }
        else
        {
            (_reelIn, _slipped) = (0f, false);
        }

        if ((now == FishingPhase.Missed && before == FishingPhase.Bite) || (now == FishingPhase.Lost && before != FishingPhase.Lost))
        {
            audio.PlayAt(AudioCueIds.FishingSnap, hero);
        }

        Await(audio, ref _landsIn, now == FishingPhase.Waiting, before != now, line.LandsAfter, dt, AudioCueIds.FishingLand, line.Bobber);
        Await(audio, ref _breaksIn, now == FishingPhase.Caught, before != now, line.BreaksAfter, dt, AudioCueIds.FishingLift, line.Bobber);
    }

    // The reel clicks while the fish is held; the line sings once when it gets off the zone.
    private void Fight(GameAudio audio, bool slipping, Vector2 hero, float dt)
    {
        if (slipping && !_slipped)
        {
            audio.PlayAt(AudioCueIds.FishingSlip, hero);
        }

        _slipped = slipping;
        _reelIn -= dt;
        if (!slipping && _reelIn <= 0f)
        {
            audio.PlayAt(AudioCueIds.FishingReel, hero);
            _reelIn = ReelEvery;
        }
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
