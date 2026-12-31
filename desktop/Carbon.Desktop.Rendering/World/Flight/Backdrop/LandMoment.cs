// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>Where the things below stand.</summary>
/// <param name="Rise">How far the land has come up, 0 below the window to 1 in place.</param>
/// <param name="Near">How near the land is, 0 at its own size to 1 at its largest.</param>
/// <param name="IslandDrop">How far the island has come down, 0 above the window to 1 in place.</param>
internal readonly record struct LandMoment(float Rise, float Near, float IslandDrop);
