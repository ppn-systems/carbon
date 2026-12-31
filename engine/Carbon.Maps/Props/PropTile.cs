// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Props;

/// <summary>The tile a prop is asked for, counted both ways.</summary>
/// <param name="World">Its world tile.</param>
/// <param name="Local">Its tile within the chunk [0..31].</param>
public readonly record struct PropTile((int X, int Y) World, (int X, int Y) Local);
