// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// The death screen's arrival: the veil fades in, then the title settles from a little above. The dialog and its buttons
/// show from the first frame; they listen a moment later (<see cref="DeathScreenWake"/>). The veil and the title read one clock.
/// </summary>
internal sealed class DeathMotion
{
    public const float VeilSeconds = 0.6f;
    public const float TitleDelay = 0.3f;
    public const float TitleSeconds = 0.22f;
    public const float TitleRisePixels = 10f;

    private float _age;

    /// <summary>Gets or sets the ReduceMotion setting: the title only fades.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Gets how opaque the veil is, 0 to 1.</summary>
    public float VeilOpacity => Math.Clamp(_age / VeilSeconds, 0f, 1f);

    /// <summary>Gets how opaque the title is, 0 to 1.</summary>
    public float TitleOpacity => Math.Clamp((_age - TitleDelay) / TitleSeconds, 0f, 1f);

    /// <summary>Gets how far above its place the title is, in whole pixels.</summary>
    public float TitleOffsetY => this.ReduceMotion
        ? 0f
        : MathF.Round(-TitleRisePixels * (1f - UiMotion.EaseOutBack((_age - TitleDelay) / TitleSeconds)));

    /// <summary>Advances while <paramref name="dead"/>; alive, the next death starts over.</summary>
    public void Step(float frameDt, bool dead) => _age = dead ? _age + MathF.Max(0f, frameDt) : 0f;
}
