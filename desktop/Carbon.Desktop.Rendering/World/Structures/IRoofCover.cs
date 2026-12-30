// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>What a roof that shows hides of the ground under it.</summary>
internal interface IRoofCover
{
    /// <summary>Gets whether <paramref name="at"/> is on a floor under a roof that shows.</summary>
    bool Hides(Vector2 at);
}
