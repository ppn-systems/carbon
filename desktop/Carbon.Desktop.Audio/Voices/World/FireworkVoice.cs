// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Audio.Playback;

namespace Carbon.Desktop.Audio.Voices.World;

/// <summary>
/// Fireworks, each heard to rise and to burst once, at any frame rate. One found high in the sky is not heard to rise, and
/// one found after its burst is not heard at all: a show already in the sky does not sound at once on arrival.
/// </summary>
internal sealed class FireworkVoice(GameAudio audio)
{
    private const float LatestRise = 0.3f;
    private const float LatestBurst = FireworkView.RiseSeconds + 0.3f;

    private uint _rose;
    private uint _burst;

    /// <summary>Plays what the sky brings in this frame.</summary>
    public void Update(ReadOnlyMemory<FireworkView> sky)
    {
        ReadOnlySpan<FireworkView> shots = sky.Span;
        uint rose = _rose;
        uint burst = _burst;
        for (int i = 0; i < shots.Length; i++)
        {
            FireworkView shot = shots[i];
            if (shot.Number > _rose)
            {
                rose = Math.Max(rose, shot.Number);
                if (shot.AgeSeconds <= LatestRise)
                {
                    audio.PlayAt(AudioCueIds.FireworkRise, shot.Position);
                }
            }

            if (shot.Number > _burst && shot.AgeSeconds >= FireworkView.RiseSeconds)
            {
                burst = Math.Max(burst, shot.Number);
                if (shot.AgeSeconds <= LatestBurst)
                {
                    audio.PlayAt(AudioCueIds.FireworkBurst, shot.Position);
                }
            }
        }

        _rose = rose;
        _burst = burst;
    }
}
