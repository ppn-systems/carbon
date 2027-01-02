// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.AI.Steering;

/// <summary>The light that stands in a world, which one that stalks never walks into (ADR-231 D4).</summary>
public interface IStalkLight
{
    /// <summary>Gets whether a building, a fire or lava lights <paramref name="position"/>.</summary>
    bool IsLit(Vector2 position);
}
