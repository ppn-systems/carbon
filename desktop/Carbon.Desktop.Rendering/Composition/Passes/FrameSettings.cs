// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.PostProcessing;

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>What the player and the preset ask of a frame.</summary>
/// <param name="Feel">The player's feel options.</param>
/// <param name="Preset">The graphics preset.</param>
/// <param name="PixelArtMode">Whether the world renders low and is scaled up (ADR-051).</param>
/// <param name="PixelScaleChoice">The chosen pixel scale, or <see langword="null"/> for automatic.</param>
/// <param name="Downed">Whether the hero is drawn downed for a preview.</param>
/// <param name="ShowSolids">Whether solid tiles are shown.</param>
internal readonly record struct FrameSettings(
    ImpactFeelOptions Feel, WorldPreset Preset, bool PixelArtMode, int? PixelScaleChoice, bool Downed, bool ShowSolids);
