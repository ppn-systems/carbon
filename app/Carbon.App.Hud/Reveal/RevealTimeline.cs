// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Ui.Skin;

namespace Carbon.App.Hud.Reveal;

/// <summary>
/// When everything of a reveal happens, in seconds from its start. The picture comes up, shakes three times harder and
/// harder and bursts. Then the things come one at a time on the stage: a reel runs, slows, hesitates between two pictures
/// and stops; the thing stands a moment and flies down into its cell while the next reel begins. The last takes longer and
/// stays. Pure: it reads no clock and draws nothing. With reduced motion nothing shakes, rolls or flies and the things
/// fade in one after another.
/// </summary>
/// <param name="Count">How many things are shown, at least one.</param>
/// <param name="Still">Whether motion is reduced.</param>
internal readonly record struct RevealTimeline(int Count, bool Still)
{
    public const int Shakes = 3;
    public const float AppearSeconds = 0.22f;
    public const float BurstAt = 1.12f;

    /// <summary>The longest a thing before the last takes, from its reel's start to the next one's.</summary>
    public const float QuickSeconds = 0.8f;

    /// <summary>The share of that in which its reel runs; in the rest it stands.</summary>
    public const float QuickRoll = 0.52f;

    /// <summary>How long the reel of the last thing runs, after others and when it is the only one.</summary>
    public const float LastRoll = 1.35f;

    public const float OnlyRoll = 1.05f;

    /// <summary>How long the light of the last thing is looked at before the reveal is whole.</summary>
    public const float LastStand = 0.65f;

    /// <summary>The longest the whole takes, however many things there are.</summary>
    public const float MostSeconds = 8f;

    /// <summary>How long a thing takes to fly down into its cell.</summary>
    public const float FlySeconds = 0.26f;

    /// <summary>The time the light of a thing takes to come.</summary>
    public const float LightSeconds = 0.35f;

    /// <summary>The same for a thing that stands only a moment.</summary>
    public const float QuickLightSeconds = 0.14f;

    /// <summary>With reduced motion: how long one thing takes to fade in, and when the next follows.</summary>
    public const float StillSeconds = 0.25f;

    public const float StillGap = 0.4f;

    // The shares of a roll: fast and slowing, then the hesitation between two pictures, then the stop.
    private const float HesitateFrom = 0.68f;
    private const float SnapFrom = 0.86f;

    private static readonly float[] s_shakeStart = [0.26f, 0.54f, 0.86f];
    private static readonly float[] s_shakeLength = [0.2f, 0.24f, 0.26f];

    // How far aside it shakes on screen, and how much it swells, each harder than the last.
    private static readonly float[] s_shakeAside = [4f, 8f, 13f];
    private static readonly float[] s_shakeSwell = [0.04f, 0.09f, 0.16f];

    /// <summary>Gets when the last reel stands; from then on everything has been seen.</summary>
    public float RollingEnd => this.StopAt(this.Count - 1);

    /// <summary>Gets when the reveal is whole.</summary>
    public float Length =>
        this.Still ? this.RollingEnd + StillSeconds : this.RollingEnd + (this.Count > 1 ? LastStand : LightSeconds);

    private float Quick =>
        this.Count > 1 ? MathF.Min(QuickSeconds, (MostSeconds - BurstAt - LastRoll - LastStand) / (this.Count - 1)) : 0f;

    public static float ShakeStart(int shake) => s_shakeStart[shake];

    /// <summary>When the thing at <paramref name="reel"/> takes the stage.</summary>
    public float RollFrom(int reel) => this.Still ? reel * StillGap : BurstAt + (reel * this.Quick);

    /// <summary>When its reel stands.</summary>
    public float StopAt(int reel) =>
        this.Still ? reel * StillGap
        : reel < this.Count - 1 ? this.RollFrom(reel) + (this.Quick * QuickRoll)
        : this.RollFrom(reel) + (this.Count > 1 ? LastRoll : OnlyRoll);

    /// <summary>When it is in its cell; until then the cell shows nothing of it.</summary>
    public float LandAt(int reel)
    {
        if (reel >= this.Count - 1)
        {
            return this.StopAt(reel) + (this.Still ? StillSeconds : LightSeconds);
        }

        return this.Still ? this.StopAt(reel + 1) : this.RollFrom(reel + 1) + FlySeconds;
    }

    /// <summary>The thing the stage belongs to at <paramref name="time"/>, or -1 before the burst.</summary>
    public int OnStage(float time)
    {
        int reel = -1;
        while (reel + 1 < this.Count && time >= this.RollFrom(reel + 1))
        {
            reel++;
        }

        return reel;
    }

    /// <summary>Where a press takes the clock from <paramref name="time"/>: the present thing's stop, or the next thing.</summary>
    public float Skip(float time)
    {
        int reel = Math.Max(0, this.OnStage(time));
        if (time < this.StopAt(reel))
        {
            return this.StopAt(reel);
        }

        return reel < this.Count - 1 ? this.RollFrom(reel + 1) : time;
    }

    /// <summary>How many pictures roll past before the thing at <paramref name="reel"/>.</summary>
    public int ReelLength(int reel) => this.Still ? 0 : 3 + (int)MathF.Round((this.StopAt(reel) - this.RollFrom(reel)) * 9f);

    /// <summary>
    /// Where <paramref name="reel"/> stands at <paramref name="time"/>, in pictures from its start: <see cref="ReelLength"/>
    /// is its thing. It runs fast and slows, hangs between the last two pictures and then falls into place.
    /// </summary>
    public float ReelPosition(int reel, float time)
    {
        int length = this.ReelLength(reel);
        float from = this.RollFrom(reel);
        float stop = this.StopAt(reel);
        if (time >= stop)
        {
            return length;
        }

        float u = MathF.Max(0f, (time - from) / (stop - from));
        float between = length - 0.5f;
        if (u < HesitateFrom)
        {
            return between * UiMotion.EaseOutCubic(u / HesitateFrom);
        }

        return u < SnapFrom
            ? between + (0.06f * MathF.Sin((u - HesitateFrom) / (SnapFrom - HesitateFrom) * MathF.PI))
            : between + (0.5f * UiMotion.EaseOutBack((u - SnapFrom) / (1f - SnapFrom)));
    }

    /// <summary>
    /// How much of the light of the last thing shows before it stops, from 0 to 1: the only forewarning there is.
    /// </summary>
    public float Forewarning(float time)
    {
        int last = this.Count - 1;
        float from = this.RollFrom(last);
        float stop = this.StopAt(last);
        if (this.Still || time < from || time >= stop)
        {
            return 0f;
        }

        float u = (time - from) / (stop - from);
        return Math.Clamp((u - HesitateFrom) / (1f - HesitateFrom), 0f, 1f);
    }

    /// <summary>How dark the stage has gone for the last thing, from 0 to 1.</summary>
    public float Dim(float time)
    {
        int last = this.Count - 1;
        if (this.Still || time < this.RollFrom(last))
        {
            return 0f;
        }

        float stop = this.StopAt(last);
        return time < stop
            ? Math.Clamp((time - this.RollFrom(last)) / 0.4f, 0f, 1f)
            : 1f - Math.Clamp((time - stop) / 0.2f, 0f, 1f);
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
        Math.Clamp(
            (time - this.StopAt(reel)) / (this.Still ? StillSeconds : reel < this.Count - 1 ? QuickLightSeconds : LightSeconds), 0f, 1f);
}
