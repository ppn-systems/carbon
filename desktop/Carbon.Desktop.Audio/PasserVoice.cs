// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Audio;

/// <summary>
/// The steps, hoofs and wings of others. Whoever has just come into sight is no news, at most four are heard at once, the
/// nearest first, and none while the engine holds the effects down: a crowd does not push down the blow the hero has to
/// hear.
/// </summary>
internal sealed class PasserVoice(GameAudio audio)
{
    /// <summary>Most sounds of passers at once.</summary>
    public const int MaxVoices = 4;

    private const int Remembered = 64;

    private readonly CreatureChoir _choir = new(audio, MaxVoices);
    private readonly SightMemory _sight = new(Remembered);
    private readonly Stride[] _strides = new Stride[Remembered];
    private readonly Vector2[] _last = new Vector2[Remembered];

    /// <summary>Plays what the passers of this frame bring; they come nearest first.</summary>
    public void Update(ReadOnlyMemory<Passer> passers, float tileSize, float dt)
    {
        ReadOnlySpan<Passer> around = passers.Span;
        _sight.Look();
        for (int i = 0; i < around.Length; i++)
        {
            Passer passer = around[i];
            Sighting sighting = _sight.See(passer.NetworkId);
            if (!sighting.IsRemembered)
            {
                continue;
            }

            int slot = sighting.Slot;
            float moved = Vector2.Distance(passer.Position, _last[slot]);
            _last[slot] = passer.Position;
            if (!sighting.Here)
            {
                _strides[slot].Reset();
                continue;
            }

            Gait gait = passer.Gait;
            if (gait == Gait.None)
            {
                _strides[slot].Reset();
                continue;
            }

            if (_strides[slot].Take(moved, GaitSounds.StrideOf(gait, moved, dt), tileSize) && audio.Engine.SfxLoadScale >= 1f &&
                GaitSounds.OtherCue(gait, passer.Biome, passer.Floor, passer.Swim) is { } cue)
            {
                _ = _choir.TryStart(cue, passer.Position, out _);
            }
        }
    }

    /// <summary>Forgets everybody: whoever is seen next is no news.</summary>
    public void Forget() => _sight.Forget();
}
