// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Audio;

/// <summary>
/// The hero's jumps, landings, splashes, strokes and steps. Steps and strokes follow the hero as drawn, not the keys: who
/// stands is silent, whatever is held down.
/// </summary>
internal sealed class HeroMovementVoice(GameAudio audio)
{
    private const float StrokeSeconds = 0.85f;
    private const float StillUnits = 0.01f;

    private Stride _stride;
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

        float moved = Vector2.Distance(now.Position, before.Position);

        // A leap of more than a tile is no walk: the hero was put somewhere else.
        if (moved > tileSize)
        {
            return;
        }

        if (moved <= StillUnits || dead || now.Aboard)
        {
            this.Forget();
        }
        else if (inDeepWater)
        {
            this.Stroke(dt);
        }
        else if (grounded)
        {
            this.Step(in now, moved, tileSize, dt);
        }
    }

    /// <summary>Starts over.</summary>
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

    // On an animal it is the animal that is heard.
    private void Step(in HeroStance now, float moved, float tileSize, float dt)
    {
        Gait gait = now.Mount == 0 ? Gait.Feet : MountGaits.Of(now.Mount) ?? Gait.Feet;
        if (_stride.Take(moved, GaitSounds.StrideOf(gait, moved, dt), tileSize))
        {
            audio.Play(GaitSounds.OwnCue(gait, now.Biome, now.Floor, now.Swim));
        }
    }
}
