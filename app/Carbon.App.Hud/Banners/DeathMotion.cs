// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Ui.Skin;

namespace Carbon.App.Hud.Banners;

/// <summary>
/// The timeline of a death on screen: the fall has the first <see cref="FallSeconds"/> to itself while the veil closes,
/// then the window comes in from below over <see cref="RiseSeconds"/>. Its buttons take the pointer from its first frame;
/// the confirm key counts only once it stands, so a press meant for the fight answers nothing.
/// </summary>
internal sealed class DeathMotion
{
    public const float FallSeconds = 0.9f;
    public const float RiseSeconds = 0.2f;
    public const float RisePixels = 32f;

    private float _age;
    private bool _down;

    /// <summary>Gets or sets the ReduceMotion setting: the window only fades.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Gets the seconds since the fall; 0 while the hero stands.</summary>
    public float Age => _down ? _age : 0f;

    /// <summary>Gets how far the veil has closed, 0 to 1.</summary>
    public float VeilOpacity => _down ? Math.Clamp(_age / FallSeconds, 0f, 1f) : 0f;

    /// <summary>Gets whether the window is on screen, and so takes a press of the pointer.</summary>
    public bool IsWindowShown => _down && _age >= FallSeconds;

    /// <summary>Gets whether the window has come to rest, and so takes the confirm key.</summary>
    public bool IsWindowStanding => _down && _age >= FallSeconds + RiseSeconds;

    /// <summary>Gets how opaque the window is, 0 to 1.</summary>
    public float WindowOpacity => _down ? Math.Clamp((_age - FallSeconds) / RiseSeconds, 0f, 1f) : 0f;

    /// <summary>Gets how far below its place the window is, in whole pixels.</summary>
    public float WindowOffsetY => this.ReduceMotion
        ? 0f
        : MathF.Round(RisePixels * (1f - UiMotion.EaseOutBack((_age - FallSeconds) / RiseSeconds)));

    /// <summary>Holds the fall at <paramref name="age"/> seconds (screenshot tool only).</summary>
    internal void Hold(float age)
    {
        _down = true;
        _age = age;
    }

    /// <summary>Advances while <paramref name="down"/>; the frame that brings the fall counts for nothing.</summary>
    public void Step(float frameDt, bool down)
    {
        _age = down && _down ? _age + MathF.Max(0f, frameDt) : 0f;
        _down = down;
    }
}
