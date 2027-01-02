// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Data;

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>A band of tiers as judged: its ores by share, and the ore of its motherlodes.</summary>
internal sealed record MineBand(int MinTier, Dictionary<MapPropKind, float> Shares, MapPropKind Motherlode, int ChamberChancePercent, MapPropKind ChamberOre);
