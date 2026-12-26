// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Audio;

/// <summary>The hero's jumps, landings, splashes, strokes and steps.</summary>
internal sealed class HeroMovementVoice(GameAudio audio)
{
    private float _stepTimer;
    private float _swimTimer;

    /// <summary>Plays what this frame's stance brings.</summary>
    public void Update(in HeroStance now, in HeroStance before, bool dead, float dt)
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

        if (!now.Moving || dead)
        {
            this.Forget();
            return;
        }

        if (inDeepWater)
        {
            _swimTimer -= dt;
            if (_swimTimer <= 0f)
            {
                audio.Play(AudioCueIds.Swim);
                _swimTimer = 0.85f;
            }

            return;
        }

        if (!grounded)
        {
            return;
        }

        _stepTimer -= dt;
        if (_stepTimer <= 0f)
        {
            audio.Play(WorldSoundCues.StepCue(now.Biome, now.Floor, now.Swim));
            _stepTimer = now.Sprinting ? 0.27f : 0.38f;
        }
    }

    /// <summary>Starts over.</summary>
    public void Forget()
    {
        _stepTimer = 0f;
        _swimTimer = 0f;
    }
}
