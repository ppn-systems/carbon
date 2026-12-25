// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>How much of the stage's motion and light the player's settings allow.</summary>
internal readonly record struct StageStyle(GraphicsQuality Quality, bool ReduceMotion, bool ReduceFlashes)
{
    public bool IsLow => this.Quality == GraphicsQuality.Low;

    /// <summary>Gets the strength of the forge light: half with reduced flashes.</summary>
    public float Light => this.ReduceFlashes ? 0.5f : 1f;

    /// <summary>Gets whether a bright burst may show.</summary>
    public bool Bursts => !this.ReduceFlashes && !this.IsLow;

    /// <summary>Gets how many sparks one blow may throw.</summary>
    public int Sparks(int wanted) => this.ReduceMotion ? 0 : this.IsLow ? Math.Min(wanted, 8) : wanted;
}

/// <summary>What one frame of the stage is drawn from.</summary>
/// <param name="Stage">The stage on the canvas.</param>
/// <param name="Item">The item on the anvil, or null for an empty anvil.</param>
/// <param name="Level">The item's forge level as the bag holds it now.</param>
/// <param name="Glow">The item's enchant aura.</param>
/// <param name="Time">The HUD clock in seconds.</param>
/// <param name="Style">The player's settings.</param>
internal readonly record struct SmithStageFrame(
    RectangleF Stage,
    CompiledItemVectorArt? Item,
    byte Level,
    EnchantGlow Glow,
    float Time,
    StageStyle Style);
