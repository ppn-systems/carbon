// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

/// <summary>The two slopes of a roof: whether the ridge runs across the screen, and where it lies.</summary>
internal readonly record struct SnowSlopes(bool RidgeAlongX, float Ridge);
