// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Fishing.Painters;

/// <summary>Where the float is in one frame.</summary>
/// <param name="Point">The point it rides on.</param>
/// <param name="Under">The cells it stands below that point.</param>
/// <param name="Shown">Whether it is in sight.</param>
/// <param name="Afloat">Whether the water covers what is below the line it floats at.</param>
/// <param name="Hook">Whether a bare hook hangs under it.</param>
internal readonly record struct FloatPose(Vector2 Point, int Under, bool Shown, bool Afloat, bool Hook);
