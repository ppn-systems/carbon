// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS.Systems;

namespace Carbon.Desktop.Audio;

/// <summary>
/// The hero's jumps, landings, splashes, strokes and steps. Steps and strokes follow the hero as drawn, not the keys: who
/// stands is silent, whatever is held down.
/// </summary>
internal sealed class HeroMovementVoice(GameAudio audio)
{
    /// <summary>World units between two steps at a walk.</summary>
    public const float WalkStride = 68f;

    /// <summary>World units between two steps at a run.</summary>
    public const float RunStride = 81f;

    // Halfway between a walk and a sprint; above it the stride is a runner's.
    private const float RunPace = (MovementSystem.BaseWalkSpeed + MovementSystem.SprintSpeed) / 2f;
    private const float StrokeSeconds = 0.85f;
    private const float StillUnits = 0.01f;

    private bool _walking;
    private float _walked;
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
            this.Step(in now, moved, dt);
        }
    }

    /// <summary>Starts over.</summary>
    public void Forget()
    {
        _walking = false;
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

    private void Step(in HeroStance now, float moved, float dt)
    {
        float stride = moved > RunPace * dt ? RunStride : WalkStride;

        // The first step of a walk comes after half a stride.
        if (!_walking)
        {
            _walking = true;
            _walked = stride / 2f;
        }

        _walked += moved;
        if (_walked >= stride)
        {
            _walked %= stride;
            audio.Play(WorldSoundCues.StepCue(now.Biome, now.Floor, now.Swim));
        }
    }
}
