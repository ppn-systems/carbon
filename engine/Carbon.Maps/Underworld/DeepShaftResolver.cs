// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Caverns;

namespace Carbon.Maps.Underworld;

/// <summary>
/// Tells the shaft of a cell, to the mine above it and to the underworld below (ADR-227 D2). It keeps one small record a
/// cell, computed once however many ask. A cached answer allocates nothing.
/// </summary>
internal sealed class DeepShaftResolver
{
    private const int MaxCachedCells = 4096;

    private readonly CaveEntranceResolver _caves;
    private readonly Func<CaveEntranceSite, DeepShaftSite> _find;
    private readonly SiteCache<DeepShaftSite> _cells = new(MaxCachedCells);

    /// <param name="caves">Where the mines are.</param>
    /// <param name="find">Finds the shaft of a mine that exists.</param>
    public DeepShaftResolver(CaveEntranceResolver caves, Func<CaveEntranceSite, DeepShaftSite> find)
    {
        _caves = caves ?? throw new ArgumentNullException(nameof(caves));
        _find = find ?? throw new ArgumentNullException(nameof(find));
    }

    public DeepShaftSite GetCell(int cellX, int cellY) =>
        _cells.TryGet(cellX, cellY, out DeepShaftSite cached) ? cached : this.Compute(cellX, cellY);

    // Apart from GetCell so that its closure is allocated only on a miss.
    private DeepShaftSite Compute(int cellX, int cellY) =>
        _cells.GetOrCompute(cellX, cellY, () =>
        {
            CaveEntranceSite site = _caves.GetCell(cellX, cellY);
            return site.Exists ? _find(site) : default;
        });
}
