// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Combat;

namespace Carbon.Desktop.Audio;

/// <summary>The heart of a hero who is badly hurt, which holds music and ambience down while it beats.</summary>
internal sealed class HeartbeatVoice(GameAudio audio)
{
    /// <summary>How far music and ambience go down while the heart beats.</summary>
    public const float DuckDecibels = -4f;

    private bool _beating;
    private float _nextBeat;

    /// <summary>Beats while the health asks for it.</summary>
    public void Update(in HeroHealth health, bool windowOpen, float dt)
    {
        _beating = LowHealthWarning.IsActive(_beating, health.Current, health.Maximum, health.Dead, windowOpen);
        if (!_beating)
        {
            _nextBeat = 0f;
            return;
        }

        // Held a few frames at a time, so it ends by itself when the director stops running.
        audio.Engine.HoldBedDuck(DuckDecibels, 0.25f);
        float period = LowHealthWarning.PeriodSeconds(health.Current / health.Maximum);
        _nextBeat = MathF.Min(_nextBeat - dt, period);
        if (_nextBeat <= 0f)
        {
            audio.Play(AudioCueIds.Heartbeat);
            _nextBeat += period;
        }
    }

    /// <summary>Stops the heart.</summary>
    public void Forget()
    {
        _beating = false;
        _nextBeat = 0f;
    }
}
