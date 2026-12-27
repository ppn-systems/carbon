// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Seasons;

namespace Carbon.Application.World.Seasons;

/// <summary>Once a second: the keeper comes or goes, then the players hear what is new. Call under the world lock.</summary>
internal sealed class SeasonStep(SeasonNow now, FestivalKeeper? keeper, SeasonNews news)
{
    public void StepLocked(ulong tick)
    {
        SeasonKind season = now.Current(out long endsAt);
        keeper?.KeepLocked(season);
        news.UpdateLocked(season, endsAt, tick);
    }
}
