// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Frame;

/// <summary>Something that stands in the world and takes its places in the order north to south.</summary>
/// <remarks>
/// No move was right: the props and the figures belong to their own areas, and both already name the order they go into.
/// </remarks>
internal interface IDepthSource
{
    void AddDepths(DepthOrder order);
}
