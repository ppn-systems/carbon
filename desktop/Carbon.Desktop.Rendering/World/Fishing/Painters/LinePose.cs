// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Fishing.Painters;

/// <summary>How the line runs from the rod's tip in one frame.</summary>
/// <param name="End">Where it ends.</param>
/// <param name="Sag">World units it hangs below the straight way, halfway.</param>
/// <param name="Tremble">World units it shakes to either side.</param>
/// <param name="Shown">Whether it runs to anything.</param>
/// <param name="Bow">How far its middle is drawn aside to pass something.</param>
internal readonly record struct LinePose(Vector2 End, float Sag, float Tremble, bool Shown, Vector2 Bow = default);
