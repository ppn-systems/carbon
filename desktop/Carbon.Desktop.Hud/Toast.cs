// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Hud;

/// <summary>One notice on screen: what it says, how often it was said and the clocks <see cref="ToastQueue"/> runs.</summary>
internal sealed class Toast
{
    public Toast(string message, NoticeTone tone, float lifetime)
    {
        this.Message = message;
        this.Tone = tone;
        this.RemainingSeconds = lifetime;
        this.Display = message;
        this.Wrapped = message;
    }

    /// <summary>Gets the notice as it was told.</summary>
    public string Message { get; }

    public NoticeTone Tone { get; }

    /// <summary>Gets how often the notice was told while on screen.</summary>
    public int Repeats { get; private set; } = 1;

    /// <summary>Gets the notice with its repeat count.</summary>
    public string Display { get; private set; }

    /// <summary>Gets <see cref="Display"/> with the count bound to the last word, so no line holds the count alone.</summary>
    public string Wrapped { get; private set; }

    public float RemainingSeconds { get; private set; }

    /// <summary>Gets the seconds since the toast arrived.</summary>
    public float Age { get; private set; }

    /// <summary>Gets the seconds since the last repeat; a new toast never pulses.</summary>
    public float PulseAge { get; private set; } = float.MaxValue;

    /// <summary>Gets where the toast lies; <see cref="ToastLayout"/> sets it.</summary>
    public ToastPlace Place { get; } = new();

    /// <summary>Counts the notice once more: the count shows, the time restarts and the plate pulses.</summary>
    public void Repeat(float lifetime)
    {
        this.Repeats++;
        this.Display = string.Create(CultureInfo.InvariantCulture, $"{this.Message} ×{this.Repeats}");
        this.Wrapped = string.Create(CultureInfo.InvariantCulture, $"{this.Message}\u00A0×{this.Repeats}");
        this.RemainingSeconds = lifetime;
        this.PulseAge = 0f;
    }

    /// <summary>Advances the clocks; returns whether the toast still has time.</summary>
    public bool Step(float seconds)
    {
        this.RemainingSeconds -= seconds;
        this.Age += seconds;
        this.PulseAge += MathF.Min(seconds, float.MaxValue - this.PulseAge);
        this.Place.Step(seconds);
        return this.RemainingSeconds > 0f;
    }
}
