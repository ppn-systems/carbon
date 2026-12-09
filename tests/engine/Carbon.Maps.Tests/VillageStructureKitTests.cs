// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Settlements;
using Xunit;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Maps.Tests;

public sealed class VillageStructureKitTests
{
    private static readonly StructureCatalog s_structures = StructureCatalog.LoadEmbedded();

    // Villages are built from what players can build (ADR-025, ADR-027, ADR-047): every structure a village can emit,
    // in any style and role, has a valid StructureCatalog entry and a craftable Builder's Hammer covering its ToolTier.
    [Fact]
    public void EveryStructureAVillageCanEmit_IsSupportedByBuildersHammers()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        StructureCatalog structures = StructureCatalog.LoadEmbedded();
        HashSet<StructureKind> emitted = [];
        List<VillagePlacement> placements = [];
        foreach (VillageStyle style in Enum.GetValues<VillageStyle>())
        {
            foreach (VillageBuildingRole role in Enum.GetValues<VillageBuildingRole>())
            {
                for (ulong seed = 1; seed <= 200; seed++)
                {
                    foreach (bool compact in new[] { false, true })
                    {
                        VillageBuildingTemplate template = VillageBuildingGenerator.Generate(role, seed, s_structures, compact);
                        (int w, int h) = template.RotatedSize(0);
                        VillagePlot plot = new(template, role, style, 0, 0, 0, (byte)w, (byte)h);
                        placements.Clear();
                        VillageBlueprint.Expand(VillageBuildingCatalog.Default, structures, plot, placements);
                        foreach (VillagePlacement p in placements)
                        {
                            _ = emitted.Add(p.Type);
                        }
                    }
                }
            }
        }

        byte maxHammerTier = 0;
        foreach (ItemArchetype item in rules.Items.All)
        {
            if (item.Category == ItemCategory.Tool && (item.Capabilities & ToolCapabilities.Build) != 0 && item.HarvestTier > maxHammerTier)
            {
                maxHammerTier = item.HarvestTier;
            }
        }

        Assert.True(maxHammerTier >= 3, "shipped item rules must provide Builder's Hammers up to tier 3");
        Assert.True(emitted.Count >= 10, $"only {emitted.Count} structure types seen");
        foreach (StructureKind type in emitted)
        {
            Assert.True(structures.TryGet(type, out StructureDefinition def) && def.Cost.Count > 0, $"{type} has no build cost in structures.json");
            Assert.True(ItemRules.RequiredBuildToolTier(def.ToolTier) <= maxHammerTier, $"no Builder's Hammer reaches tier {def.ToolTier} for {type}");
        }
    }
}
