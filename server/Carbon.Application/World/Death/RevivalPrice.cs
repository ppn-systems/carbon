// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;

namespace Carbon.Application.World.Death;

/// <summary>What standing up where one fell costs: told with the death, charged with the request.</summary>
internal sealed class RevivalPrice(WorldTables tables)
{
    public int Diamonds => tables.DeathPenalty?.InPlaceReviveDiamonds ?? 1;
}
