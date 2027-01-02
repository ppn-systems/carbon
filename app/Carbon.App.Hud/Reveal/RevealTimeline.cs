// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Ui.Skin;

namespace Carbon.App.Hud.Reveal;

/// <summary>
/// When everything of a reveal happens, in seconds from its start: the picture comes up, shakes three times harder and
/// harder and bursts, then one reel for each thing runs and they stop from the left. Pure: it reads no clock and draws
/// nothing. With reduced motion nothing shakes or rolls and the things only fade in.
/// </summary>
/// <param name="Count">How many things are shown, at least one.</param>
/// <param name="Still">Whether motion is reduced.</param>
internal readonly record struct RevealTimeline(int Count, bool Still)
{
    public const int Shakes = 3;
    public const float AppearSeconds = 0.22f;
    public const float BurstAt = 1.12f;
    public const float RollStart = 1.18f;
    public const float FirstStop = 2.1f;

    /// <summary>The longest the stops of all reels are spread over.</summary>
    public const float StopSpread = 2f;

    /// <summary>The longest gap between two stops.</summary>
    public const float StopGap = 0.32f;

    /// <summary>The time a reel takes back from its overshoot.</summary>
    public const float SettleSeconds = 0.17f;

    /// <summary>The time the light of a thing takes to come.</summary>
    public const float LightSeconds = 0.35f;

    /// <summary>How long the things take to fade in with reduced motion.</summary>
    public const float StillSeconds = 0.3f;

    /// <summary>How far past its thing a reel runs, in places.</summary>
    public const float Overshoot = 0.2f;

    private static readonly float[] s_shakeStart = [0.26f, 0.54f, 0.86f];
    private static readonly float[] s_shakeLength = [0.2f, 0.24f, 0.26f];

    // How far aside it shakes on screen, and how much it swells, each harder than the last.
    private static readonly float[] s_shakeAside = [4f, 8f, 13f];
    private static readonly float[] s_shakeSwell = [0.04f, 0.09f, 0.16f];

    /// <summary>Gets when the last reel stands; from then on everything is shown.</summary>
    public float RollingEnd => this.StopAt(this.Count - 1);

    /// <summary>Gets when the last light has come.</summary>
    public float Length => this.Still ? StillSeconds : this.RollingEnd + LightSeconds;

    public static float ShakeStart(int shake) => s_shakeStart[shake];

    /// <summary>When the reel at <paramref name="reel"/> stands on its thing.</summary>
    public float StopAt(int reel) =>
        this.Still ? 0f : FirstStop + (reel * (this.Count > 1 ? MathF.Min(StopGap, StopSpread / (this.Count - 1)) : 0f));

    /// <summary>How many pictures roll past the window of <paramref name="reel"/> before its thing.</summary>
    public int ReelLength(int reel) => this.Still ? 0 : 5 + (int)MathF.Round((this.StopAt(reel) - RollStart) * 8f);

    /// <summary>
    /// Where <paramref name="reel"/> stands at <paramref name="time"/>, in pictures from its start: <see cref="ReelLength"/>
    /// is its thing. It slows, runs a little past and comes back.
    /// </summary>
    public float ReelPosition(int reel, float time)
    {
        int length = this.ReelLength(reel);
        float stop = this.StopAt(reel);
        if (time >= stop)
        {
            return length;
        }

        if (time <= RollStart)
        {
            return 0f;
        }

        float settle = stop - SettleSeconds;
        if (time < settle)
        {
            return (length + Overshoot) * UiMotion.EaseOutCubic((time - RollStart) / (settle - RollStart));
        }

        float back = (time - settle) / SettleSeconds;
        return length + (Overshoot * (1f - (back * back * (3f - (2f * back)))));
    }

    /// <summary>
    /// How the picture in the middle shakes at <paramref name="time"/>: how far aside it is, how much larger than itself,
    /// and how much light leaks from it.
    /// </summary>
    public void Shake(float time, out float aside, out float swell, out float leak)
    {
        aside = 0f;
        swell = 0f;
        leak = 0f;
        if (this.Still)
        {
            return;
        }

        for (int i = 0; i < Shakes; i++)
        {
            float age = time - s_shakeStart[i];
            if (age < 0f)
            {
                break;
            }

            // What a shake added in light stays; what it moved dies out.
            leak = (i + 1f) / Shakes * UiMotion.EaseOutCubic(age / s_shakeLength[i]);
            if (age < s_shakeLength[i])
            {
                float rest = 1f - (age / s_shakeLength[i]);
                aside = MathF.Sin(age * 62f) * s_shakeAside[i] * rest;
                swell = MathF.Sin(age / s_shakeLength[i] * MathF.PI) * s_shakeSwell[i];
            }
        }
    }

    /// <summary>How much of the light of the thing at <paramref name="reel"/> has come, from 0 to 1.</summary>
    public float Light(int reel, float time) =>
        this.Still ? Math.Clamp(time / StillSeconds, 0f, 1f) : Math.Clamp((time - this.StopAt(reel)) / LightSeconds, 0f, 1f);
}
