// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// The timeline of the realm breakthrough banner: a line grows from the centre, the band opens around it, the title
/// settles, motes rise, and at the end the band closes. With <see cref="ReduceMotion"/> it only fades.
/// </summary>
internal readonly record struct RealmBannerMotion(float Age, float Remaining, bool Held, bool ReduceMotion)
{
    public const float LineSeconds = 0.18f;
    public const float OpenSeconds = 0.16f;
    public const float TitleSeconds = 0.22f;
    public const float CloseSeconds = 0.3f;
    public const float MoteSeconds = 1.2f;
    public const float TitleRisePixels = 10f;

    // 0 while the banner stays, rising to 1 as it closes.
    private float Closing => this.Held ? 0f : Math.Clamp(1f - (this.Remaining / CloseSeconds), 0f, 1f);

    /// <summary>Gets how much of the line's length is drawn, 0 to 1.</summary>
    public float Line => this.ReduceMotion ? 1f : UiMotion.EaseOutCubic(this.Age / LineSeconds);

    /// <summary>Gets how far the band is open, 0 to 1.</summary>
    public float Open => this.ReduceMotion
        ? 1f
        : UiMotion.EaseOutCubic((this.Age - LineSeconds) / OpenSeconds) * (1f - UiMotion.EaseInCubic(this.Closing));

    /// <summary>Gets how opaque the line and band are, 0 to 1.</summary>
    public float Opacity => (this.ReduceMotion ? Math.Clamp(this.Age / LineSeconds, 0f, 1f) : 1f) * (1f - UiMotion.EaseInCubic(this.Closing));

    /// <summary>Gets how opaque the title and its hint are, 0 to 1.</summary>
    public float TitleOpacity => Math.Clamp((this.Age - (this.ReduceMotion ? 0f : LineSeconds)) / TitleSeconds, 0f, 1f) * (1f - this.Closing);

    /// <summary>Gets how far above its place the title is, in whole pixels.</summary>
    public float TitleOffsetY => this.ReduceMotion
        ? 0f
        : MathF.Round(-TitleRisePixels * (1f - UiMotion.EaseOutBack((this.Age - LineSeconds) / TitleSeconds)));

    /// <summary>Gets how far through their rise the motes are, or -1 when none show.</summary>
    public float Motes
    {
        get
        {
            float t = (this.Age - LineSeconds) / MoteSeconds;
            return this.ReduceMotion || t < 0f || t > 1f ? -1f : t;
        }
    }
}
