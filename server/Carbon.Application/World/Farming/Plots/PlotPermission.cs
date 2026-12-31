// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using Carbon.Application.World.Farming.Irrigation;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Social.Notices;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Farming.Plots;

/// <summary>
/// Whether a new plot or sprinkler may be built (ADR-103 D1, ADR-125 D1): on farm soil, and no more than the limit. Asked
/// on the tick, so builds cannot race.
/// </summary>
internal sealed class PlotPermission
{
    private readonly FarmingRules _rules;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly FarmPlotBook _book;
    private readonly SprinklerCoverage _sprinklers;
    private readonly OwnerNotices _notices;
    private readonly NoFarmland _noFarmland;

    public PlotPermission(
        FarmingRules rules, ChunkWorld2D chunkWorld, FarmPlotBook book, SprinklerCoverage sprinklers, OwnerNotices notices, NoFarmland noFarmland)
    {
        _rules = rules;
        _chunkWorld = chunkWorld;
        _book = book;
        _sprinklers = sprinklers;
        _notices = notices;
        _noFarmland = noFarmland;
    }

    public BuildOutcomeCode Check(ulong ownerId, StructureKind type, int tileX, int tileY)
    {
        if (!BuildingFoundation.IsFarmland(_chunkWorld.Chunks.LoadTile(tileX, tileY).Biome))
        {
            return _noFarmland.Refuse(ownerId);
        }

        if (FarmingRules.IsSprinkler(type))
        {
            return this.Limit(ownerId, _sprinklers.CountOf(ownerId), _rules.SprinklerLimit, SystemNoticeKind.SprinklerLimit);
        }

        return this.Limit(ownerId, _book.CountOf(ownerId), _rules.PlotLimit, SystemNoticeKind.FarmPlotLimit);
    }

    private BuildOutcomeCode Limit(ulong ownerId, int count, int limit, SystemNoticeKind notice)
    {
        if (count < limit)
        {
            return BuildOutcomeCode.Ok;
        }

        _notices.Tell(ownerId, notice, limit.ToString(CultureInfo.InvariantCulture));
        return BuildOutcomeCode.PermissionDenied;
    }
}
