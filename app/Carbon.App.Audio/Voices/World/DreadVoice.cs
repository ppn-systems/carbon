// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Audio.Playback;
using Carbon.Graphics.Audio.Spatial;

namespace Carbon.App.Audio.Voices.World;

/// <summary>
/// What the underworld is heard to do (prompt 477): each sign from its place, the layer that grows with the dread, the
/// held breath after a sign, the hush, and the small sound of a creature that really lies hidden. Allocation-free.
/// </summary>
internal sealed class DreadVoice(GameAudio audio)
{
    // How far off the layer can be put; as the cue's maxDistance.
    private const float LayerFarthest = 1000f;
    private const float LayerFrom = 0.12f;

    private const float SilenceDecibels = -12f;
    private const float HushDecibels = -80f;

    private readonly SoundLoop _layer = new(AudioCueIds.DreadLayer);
    private uint _heard;
    private float _untilTick;
    private uint _ticks;

    /// <summary>Sounds a frame of the dread.</summary>
    public void Update(in DreadView dread, Vector2 listener, float dt)
    {
        Sign sign = dread.Sign;
        if (sign.Kind != SignKind.None && sign.Number != _heard)
        {
            _heard = sign.Number;
            this.Sound(sign.Kind, sign.Place, listener, 1f);
        }

        bool hush = sign.Kind == SignKind.Hush;
        if (hush || dread.Silence)
        {
            audio.Engine.HoldBedDuck(hush ? HushDecibels : SilenceDecibels, 0.2f);
        }

        // A looped voice has no volume of its own to set, so the layer comes nearer as the dread grows. Straight below
        // the listener, it is on neither side.
        bool layered = dread.Below && !hush && dread.Level > LayerFrom;
        float near = MathF.Sqrt(Math.Clamp(dread.Level, 0f, 1f));
        float away = SpatialPanner.ReferenceDistance + ((1f - near) * (LayerFarthest - SpatialPanner.ReferenceDistance));
        audio.Keep(_layer, layered, listener + new Vector2(0f, away));

        this.Tick(dread.Creature, dt);
    }

    /// <summary>
    /// Sounds what a sign is heard as, from a place, for a sign or for a creature that is really there.
    /// </summary>
    /// <param name="kind">Whose sound it is.</param>
    /// <param name="place">Where it comes from.</param>
    /// <param name="listener">Where the hero hears it.</param>
    /// <param name="strength">
    /// 1 as it is at that place; less is fainter: heard as from so much farther off, the same way.
    /// </param>
    public void Sound(SignKind kind, Vector2 place, Vector2 listener, float strength)
    {
        if (strength > 0f && WorldSoundCues.SignCue(kind) is { } cue)
        {
            audio.PlayAt(cue, listener + ((place - listener) / MathF.Min(1f, strength)));
        }
    }

    // A creature that lies hidden ticks again and again from where it is: what is not there is heard once.
    private void Tick(Vector2? creature, float dt)
    {
        if (creature is not { } at)
        {
            _untilTick = 0.4f;
            return;
        }

        _untilTick -= dt;
        if (_untilTick <= 0f)
        {
            _untilTick = 2.2f + (0.3f * (++_ticks % 3));
            audio.PlayAt(AudioCueIds.DreadHidden, at);
        }
    }
}
