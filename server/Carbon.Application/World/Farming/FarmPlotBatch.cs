// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence.World;

namespace Carbon.Application.World.Farming;

/// <summary>The plot writes of one flush.</summary>
internal sealed record FarmPlotBatch(List<FarmPlotRecord> Plots, List<(int TileX, int TileY)> Removed, Dictionary<long, HashSet<Guid>> Touched);
