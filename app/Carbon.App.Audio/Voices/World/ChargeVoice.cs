// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Audio.Playback;

namespace Carbon.App.Audio.Voices.World;

/// <summary>
/// Charges, each heard to start burning and to go off once, at any frame rate. One found with its fuse half gone is not
/// heard to start, and one found long after its blast is not heard at all.
/// </summary>
internal sealed class ChargeVoice(GameAudio audio)
{
    private const float LatestFuse = 0.4f;
    private const float LatestBlast = 0.4f;
    private const float LongFuseSeconds = 3.5f;

    // Fuses differ in length, so blasts do not come in the order the charges were lit: each number has its own slot.
    private readonly uint[] _burst = new uint[96];
    private uint _lit;

    /// <summary>Plays what the charges do in this frame.</summary>
    public void Update(ReadOnlyMemory<ChargeView> charges)
    {
        ReadOnlySpan<ChargeView> all = charges.Span;
        uint lit = _lit;
        for (int i = 0; i < all.Length; i++)
        {
            ChargeView charge = all[i];
            if (charge.Number > _lit)
            {
                lit = Math.Max(lit, charge.Number);
                if (charge.Age <= LatestFuse)
                {
                    audio.PlayAt(charge.FuseSeconds > LongFuseSeconds ? AudioCueIds.ChargeFuseLong : AudioCueIds.ChargeFuse, charge.At);
                }
            }

            ref uint burst = ref _burst[charge.Number % (uint)_burst.Length];
            if (charge.SecondsToBlast <= 0f && burst != charge.Number)
            {
                burst = charge.Number;
                if (-charge.SecondsToBlast <= LatestBlast)
                {
                    audio.PlayAt(AudioCueIds.ChargeBlast, charge.At);
                }
            }
        }

        _lit = lit;
    }
}
