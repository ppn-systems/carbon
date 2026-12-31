// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Sky.Motes;

/// <summary>A whole waterfall: neighbouring water tiles above the sky make one.</summary>
/// <param name="First">Index of its westmost column.</param>
/// <param name="Count">How many columns it has.</param>
internal readonly record struct Fall(int First, int Count);
