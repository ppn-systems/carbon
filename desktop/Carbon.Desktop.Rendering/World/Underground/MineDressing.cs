// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>A thing lying before the mouth of a mine, from the north-west corner of its tile, in world units.</summary>
internal readonly record struct MineDressing(MapPropKind Prop, float X, float Y, float Scale);
