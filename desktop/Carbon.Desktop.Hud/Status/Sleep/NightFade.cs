// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Days;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Hud.Status.Sleep;

/// <summary>
/// How dark the screen is while a night is slept (ADR-200 D7): it darkens while the player dozes off and brightens on
/// the morning, or at once when the sleep is broken. With reduced motion both are a short fade.
/// </summary>
internal sealed class NightFade
{
    private const float DarkenSeconds = 0.8f;
    private const float BrightenSeconds = 0.9f;
    private const float ShortSeconds = 0.15f;

    // The morning stays dark this long, so the change of light is not seen happening.
    private const float HeldSeconds = 0.25f;

    private uint _serial;
    private float _held;
    private float _darkness;

    /// <summary>Gets how dark the screen is, from 0 to 1, eased.</summary>
    public float Darkness => _darkness * _darkness * (3f - (2f * _darkness));

    /// <summary>Gets whether the screen brightens, or stays dark, because the morning came.</summary>
    public bool IsMorning { get; private set; }

    public void Step(in NightSleepView night, float seconds, bool reduceMotion)
    {
        if (night.Serial != _serial)
        {
            _serial = night.Serial;
            this.Take(night.State);
        }

        bool dark = night.State == NightSleepState.Dozing;
        if (_held > 0f)
        {
            _held -= seconds;
            dark = true;
        }

        float span = reduceMotion ? ShortSeconds : dark ? DarkenSeconds : BrightenSeconds;
        _darkness = Math.Clamp(_darkness + ((dark ? seconds : -seconds) / span), 0f, 1f);
    }

    private void Take(NightSleepState state)
    {
        this.IsMorning = state == NightSleepState.Morning || (this.IsMorning && state == NightSleepState.None);
        if (state == NightSleepState.Morning)
        {
            _held = HeldSeconds;
        }
    }
}
