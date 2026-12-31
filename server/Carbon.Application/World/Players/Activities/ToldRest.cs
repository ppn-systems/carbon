// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Vitals;

namespace Carbon.Application.World.Players.Activities;

/// <summary>A rest as it is told: the mode and, for a sleeper, the bed.</summary>
internal readonly record struct ToldRest(RestMode Mode, int BedTileX, int BedTileY)
{
    public static ToldRest Of(RestMode mode, int bedTileX, int bedTileY) =>
        mode is RestMode.Sleeping or RestMode.SleepingComfortable ? new ToldRest(mode, bedTileX, bedTileY) : new ToldRest(mode, 0, 0);
}
