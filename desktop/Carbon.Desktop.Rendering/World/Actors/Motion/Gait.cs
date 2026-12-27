// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>What a stride is measured against.</summary>
/// <param name="DrawnHeight">The height the figure is drawn at; 0 for its rig's own.</param>
/// <param name="Pace">
/// The speed it patrols at, above 1.3 times which it runs; 0 to judge by the speed its walk clip is made for.
/// </param>
internal readonly record struct Gait(float DrawnHeight = 0f, float Pace = 0f);
