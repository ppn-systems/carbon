// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration;

namespace Carbon.Desktop.Hud.ItemCells;

/// <summary>The settings a thing on a stage is drawn under.</summary>
/// <param name="Light">The renderer's quality, which decides whether there is a light at all.</param>
/// <param name="Sheen">How the thing's gear glows: still with Reduce Flashes.</param>
/// <param name="ReduceMotion">Whether the thing keeps its size.</param>
/// <param name="ReduceFlashes">Whether the flare is dimmed.</param>
internal readonly record struct ThingStageStyle(GraphicsQuality Light, GraphicsQuality Sheen, bool ReduceMotion, bool ReduceFlashes);
