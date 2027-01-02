// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Audio.Creatures;
using Carbon.App.Audio.Playback;
using Carbon.App.Audio.Tracking;
using Carbon.Maps.Hydrology;

namespace Carbon.App.Audio.Voices.World;

/// <summary>
/// The hero's jumps, landings, splashes, strokes, steps, the wash of their boat and the call of their animal. Steps, strokes
/// and the wash follow the hero as drawn, not the keys: who stands or lies still is silent, whatever is held down.
/// </summary>
internal sealed class HeroMovementVoice(GameAudio audio)
{
    private const float StrokeSeconds = 0.85f;

    private Stride _stride;
    private RidingCall _call;
    private float _strokeWait;

    /// <summary>Plays what this frame's stance brings.</summary>
    public void Update(in HeroStance now, in HeroStance before, float tileSize, bool dead, float dt)
    {
        bool grounded = now.JumpHeight <= 0.01f;
        bool wasGrounded = before.JumpHeight <= 0.01f;
        if (wasGrounded && !grounded)
        {
            audio.Play(AudioCueIds.Jump);
        }
        else if (!wasGrounded && grounded)
        {
            audio.Play(WorldSoundCues.LandingCue(now.Swim));
        }

        bool inDeepWater = now.Swim is SwimState.Swimming or SwimState.Diving;
        if (inDeepWater && before.Swim is SwimState.Walking or SwimState.Wading)
        {
            audio.Play(AudioCueIds.Splash);
        }

        // Into the lava and out of it: the heavy splash, and the hiss of what meets it.
        if (now.InLava != before.InLava && !dead)
        {
            audio.Play(AudioCueIds.Splash);
            audio.Play(AudioCueIds.SkillFire);
        }

        float moved = Vector2.Distance(now.Position, before.Position);

        if (Stride.IsLeap(moved, tileSize))
        {
            return;
        }

        if (Stride.IsStill(moved) || dead)
        {
            this.Forget();
        }
        else if (now.Aboard)
        {
            this.Way(Gait.Boat, in now, moved, tileSize, dt);
        }
        else if (inDeepWater)
        {
            this.Stroke(dt);
        }
        else if (grounded)
        {
            // On an animal it is the animal that is heard.
            this.Way(now.Mount == 0 ? Gait.Feet : MountGaits.Of(now.Mount) ?? Gait.Feet, in now, moved, tileSize, dt);
        }
    }

    /// <summary>Calls the hero's animal when they have just got on it.</summary>
    public void Ride(ushort mount, float dt)
    {
        if (_call.Take(mount, dt))
        {
            audio.Play(AudioCueIds.MountCall);
        }
    }

    /// <summary>Arrives in another world: what the hero rides there is no news.</summary>
    public void Arrive() => _call.Forget();

    /// <summary>Starts the walk over.</summary>
    public void Forget()
    {
        _stride.Reset();
        _strokeWait = 0f;
    }

    private void Stroke(float dt)
    {
        _strokeWait -= dt;
        if (_strokeWait <= 0f)
        {
            audio.Play(AudioCueIds.Swim);
            _strokeWait = StrokeSeconds;
        }
    }

    private void Way(Gait gait, in HeroStance now, float moved, float tileSize, float dt)
    {
        if (_stride.Take(moved, GaitSounds.StrideOf(gait, moved, dt), tileSize))
        {
            audio.Play(GaitSounds.OwnCue(gait, now.Biome, now.Floor, now.Swim));
        }
    }
}
