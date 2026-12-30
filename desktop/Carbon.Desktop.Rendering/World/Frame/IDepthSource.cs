// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Frame;

/// <summary>Something that stands in the world and takes its places in the order north to south.</summary>
internal interface IDepthSource
{
    void AddDepths(DepthOrder order);
}
