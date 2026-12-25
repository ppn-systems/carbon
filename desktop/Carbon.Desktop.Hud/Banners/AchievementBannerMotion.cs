// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// The timeline of the achievement plate: it settles from a little above in <see cref="InSeconds"/> and leaves in
/// <see cref="OutSeconds"/>. With <see cref="ReduceMotion"/> it only fades.
/// </summary>
internal readonly record struct AchievementBannerMotion(float Age, float Remaining, bool ReduceMotion)
{
    public const float InSeconds = 0.18f;
    public const float OutSeconds = 0.13f;
    public const float SlidePixels = 12f;

    /// <summary>Gets how opaque the plate is, 0 to 1.</summary>
    public float Opacity =>
        Math.Clamp(this.Age / InSeconds, 0f, 1f) * (1f - UiMotion.EaseInCubic(1f - (this.Remaining / OutSeconds)));

    /// <summary>Gets how far above its place the plate is, in whole pixels.</summary>
    public float OffsetY => this.ReduceMotion ? 0f : MathF.Round(-SlidePixels * (1f - UiMotion.EaseOutBack(this.Age / InSeconds)));
}
