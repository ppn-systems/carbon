// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Hud.Build;

/// <summary>The buildable pieces of one category, one page of them at a time.</summary>
internal sealed class BuildPieceList
{
    private readonly List<StructureDefinition> _shown = new(16);

    public IReadOnlyList<StructureDefinition> Shown => _shown;

    public int Page { get; private set; }

    public int Pages { get; private set; } = 1;

    public void Collect(StructureCatalog catalog, StructureCategory category, int page, int perPage)
    {
        _shown.Clear();
        IReadOnlyList<StructureDefinition> all = catalog.Definitions;
        int total = 0;
        for (int i = 0; i < all.Count; i++)
        {
            total += Fits(all[i], category) ? 1 : 0;
        }

        this.Pages = Math.Max(1, (total + perPage - 1) / perPage);
        this.Page = Math.Clamp(page, 0, this.Pages - 1);
        int skip = this.Page * perPage;
        for (int i = 0; i < all.Count && _shown.Count < perPage; i++)
        {
            if (Fits(all[i], category) && skip-- <= 0)
            {
                _shown.Add(all[i]);
            }
        }
    }

    public void Clear()
    {
        _shown.Clear();
        this.Page = 0;
        this.Pages = 1;
    }

    private static bool Fits(StructureDefinition piece, StructureCategory category) => piece.Buildable && piece.Category == category;
}
