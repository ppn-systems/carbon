// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>Where a river rises: a cell of the routing grid and its elevation.</summary>
internal readonly record struct Spring(float Relief, int Cx, int Cy);
