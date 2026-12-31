// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Audio.Creatures;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Tracking;

namespace Carbon.Desktop.Audio.Voices.World;

/// <summary>
/// The steps, hoofs, wings, washes and animal calls of others. Whoever has just come into sight is no news, at most four are heard at once, the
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
    private readonly RidingCall[] _calls = new RidingCall[Remembered];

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
            if (!sighting.Known)
            {
                _calls[slot] = default;
            }

            if (!sighting.Here)
            {
                _calls[slot].Forget();
            }

            if (_calls[slot].Take(passer.Mount, dt))
            {
                this.Start(AudioCueIds.OtherMountCall, passer.Position);
            }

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

            if (_strides[slot].Take(moved, GaitSounds.StrideOf(gait, moved, dt), tileSize) &&
                GaitSounds.OtherCue(gait, passer.Biome, passer.Floor, passer.Swim) is { } cue)
            {
                this.Start(cue, passer.Position);
            }
        }
    }

    /// <summary>Forgets everybody: whoever is seen next is no news.</summary>
    public void Forget() => _sight.Forget();

    // None starts while the engine holds the effects down.
    private void Start(string cue, Vector2 position)
    {
        if (audio.Engine.SfxLoadScale >= 1f)
        {
            _ = _choir.TryStart(cue, position, out _);
        }
    }
}
