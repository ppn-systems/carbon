// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Settings;

namespace Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

/// <summary>How much of the stage's motion and light the player's settings allow.</summary>
internal readonly record struct StageStyle(GraphicsQuality Quality, bool ReduceMotion, bool ReduceFlashes)
{
    public bool IsLow => this.Quality == GraphicsQuality.Low;

    /// <summary>Gets the strength of the forge light: half with reduced flashes.</summary>
    public float Light => this.ReduceFlashes ? 0.5f : 1f;

    /// <summary>Gets whether the light around the item stands still instead of breathing or shifting.</summary>
    public bool StillRim => this.ReduceFlashes || this.IsLow;

    /// <summary>Gets whether a bright burst may show.</summary>
    public bool Bursts => !this.ReduceFlashes && !this.IsLow;

    /// <summary>Gets how many sparks one blow may throw.</summary>
    public int Sparks(int wanted) => this.ReduceMotion ? 0 : this.IsLow ? Math.Min(wanted, 8) : wanted;
}
