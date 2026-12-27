// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Testing;

/// <summary>The shipped structure and village catalogs, parsed once, for the tests that build or load structures.</summary>
internal static class TestStructures
{
    public static StructureCatalog Shipped { get; } = StructureCatalog.LoadEmbedded();

    public static VillageBuildingCatalog Villages { get; } = VillageBuildingCatalog.LoadEmbedded(Shipped);

    /// <summary>The full-health tile of a shipped kind.</summary>
    public static StructureTile Blueprint(StructureKind kind) =>
        Shipped.TryGet(kind, out StructureDefinition definition) ? definition.CreateTile() : StructureTile.Empty;
}
